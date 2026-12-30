// AMD Bug Reporter+ | Diffusion gratuite, revente interdite. Voir LICENSE.
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AmdBugReporter;

internal static class TestsMisesAJour
{
    static byte[] Fiche(string version,bool brouillon=false,bool beta=false)=>
        Encoding.ASCII.GetBytes("{\"tag_name\":\""+version+"\",\"draft\":"+(brouillon?"true":"false")+
            ",\"prerelease\":"+(beta?"true":"false")+"}");
    static byte[] Paquet(string entree="AMD Bug Reporter+.exe")
    {
        using var donnees=new MemoryStream();
        using(var z=new ZipArchive(donnees,ZipArchiveMode.Create,true)){
            foreach(var nom in new[]{entree,"LICENSE","LISEZ-MOI.txt"}){
                using var sortie=z.CreateEntry(nom).Open();
                sortie.WriteByte(42);
            }
        }
        return donnees.ToArray();
    }
    internal static async Task Executer(Action<bool,string> verifier)
    {
        var actuelle=new Version(1,4,0);
        foreach(var nom in new[]{"AMD Bug Reporter+.exe","Sentinelle.exe"}){
            var prefixe=Installation.PrefixePour(nom);
            verifier(prefixe!=null && Installation.CiblePour(prefixe+Guid.NewGuid().ToString("N")+".exe")==nom,
                "chemin conservé "+nom);
            verifier(Installation.CiblePour(prefixe+"invalide.exe")==null,"auxiliaire invalide");
        }
        verifier(Installation.PrefixePour("autre.exe")==null,"fichier de destination inattendu");
        foreach(var v in new[]{"v1.4.0","v1.3.9","v0.9.9"})
            verifier(MiseAJour.LireVersion(Fiche(v),actuelle)==null,"version identique ou ancienne");
        verifier(MiseAJour.LireVersion(Fiche("v1.10.0"),actuelle)==new Version(1,10,0),"comparaison numérique");
        verifier(MiseAJour.LireVersion(Fiche("v2.0.0",true),actuelle)==null,"brouillon");
        verifier(MiseAJour.LireVersion(Fiche("v2.0.0-beta",false,true),actuelle)==null,"préversion");
        foreach(var v in new[]{"1.4.1","v02.0.0","v1.4","v1.4.1.1","v2.0.1-alpha","v2.0.0/","v65535.0.0"}){
            bool refuse=false;
            try{MiseAJour.LireVersion(Fiche(v),actuelle);}catch(InvalidDataException){refuse=true;}
            verifier(refuse,"version invalide");
        }
        foreach(var s in new[]{"http://github.com/x","https://github.com.invalid/","https://github.com:1234/x","file:///x"})
            verifier(!MiseAJour.HotePermis(new Uri(s)),"destination refusée");
        verifier(MiseAJour.HotePermis(new Uri("https://release-assets.githubusercontent.com/")),"hébergeur GitHub");
        using var cle=new RSACng(2048);
        byte[] module=cle.ExportParameters(false).Modulus;
        byte[] Signer(byte[] a)=>cle.SignData(a,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
        byte[] archive=Paquet(),signature=Signer(archive);
        int requetes=0;
        Task<MiseAJour> Essai(byte[] a,byte[] sig,string tag="v1.4.1")=>MiseAJour.Obtenir(actuelle,(url,max)=>{
            requetes++;
            if(url=="https://api.github.com/repos/saliox/AMD-Bug-Reporter-Plus/releases/latest")return Task.FromResult(Fiche(tag));
            string racine="https://github.com/saliox/AMD-Bug-Reporter-Plus/releases/download/v1.4.1/AMD-Bug-Reporter-Plus-Windows-x64.zip";
            if(url==racine+".sig")return Task.FromResult(sig);
            if(url==racine)return Task.FromResult(a);
            throw new Exception("URL de téléchargement inattendue");
        },module);
        verifier(await Essai(archive,signature,"v1.4.0")==null && requetes==1,"aucun téléchargement inutile");
        var bon=await Essai(archive,signature);
        verifier(bon.Version==new Version(1,4,1)&&bon.Binaire.SequenceEqual(new byte[]{42})&&requetes==4,
            "archive de test signée, validation et extraction");
        async Task Refus(Task<MiseAJour> essai,string nom)
        {
            bool refuse=false;
            try{await essai;}catch(InvalidDataException){refuse=true;}catch(CryptographicException){refuse=true;}
            verifier(refuse,nom);
        }
        var endommage=(byte[])archive.Clone();endommage[0]^=1;
        await Refus(Essai(endommage,signature),"archive altérée");
        await Refus(Essai(archive.Take(archive.Length/2).ToArray(),signature),"transfert incomplet");
        await Refus(Essai(archive,new byte[0]),"signature absente");
        await Refus(Essai(archive,new byte[signature.Length]),"signature incorrecte");
        var autre=Paquet("../AMD Bug Reporter+.exe");
        await Refus(Essai(autre,Signer(autre)),"entrée hors périmètre");
        var archivePrecedente=Paquet("Sentinelle.exe");
        await Refus(Essai(archivePrecedente,Signer(archivePrecedente)),"ancien format refusé sur le canal actuel");
        bool limite=false;
        try{await MiseAJour.LireFlux(new MemoryStream(archive),2,CancellationToken.None);}
        catch(InvalidDataException){limite=true;}
        verifier(limite,"limite de taille");
        var profil=Registre.Neuf(DateTime.UtcNow,false);
        var terminer=new TaskCompletionSource<MiseAJour>();
        int appels=0;
        using var maj=new Actualiseur(profil,()=>true,ct=>{appels++;return terminer.Task;});
        verifier(maj.Auto && !profil.Automatique && maj.Echeance(DateTime.UtcNow.AddMinutes(1)),"consentements indépendants");
        var premier=maj.Verifier();
        await maj.Verifier();
        verifier(appels==1 && maj.EnCours,"vérification unique");
        maj.Basculer(false);terminer.SetResult(bon);await premier;
        verifier(!maj.EnCours && !maj.Auto && maj.Prete==null && !maj.Echeance(DateTime.UtcNow.AddDays(1)),
            "annulation pendant le téléchargement");
        await maj.Verifier();
        verifier(maj.Prete==bon&&!maj.Auto&&!profil.Automatique,"mode manuel");
        maj.Basculer(true);maj.Basculer(false);
        verifier(maj.Prete==null,"désactivation avant la sortie");
        maj.Basculer(true);
        verifier(!maj.Echeance(DateTime.UtcNow.AddHours(23))&&maj.Echeance(DateTime.UtcNow.AddHours(25)),
            "une vérification quotidienne");
        profil.DerniereVerification=default;
        using var panne=new Actualiseur(profil,()=>true,ct=>Task.FromException<MiseAJour>(new IOException()));
        await panne.Verifier();
        verifier(panne.Prete==null && !panne.Echeance(DateTime.UtcNow.AddMinutes(10)) &&
            panne.Echeance(DateTime.UtcNow.AddMinutes(16)),"reprise différée hors ligne");
        string dir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"Sentinelle-MAJ-"+Guid.NewGuid().ToString("N"))).FullName;
        var cible=Path.Combine(dir,"exemple.txt");var candidat=cible+".new";var ancien=cible+".bak";
        try{
            File.WriteAllText(cible,"A");
            File.WriteAllText(candidat,"B");
            verifier(!Installation.Remplacer(cible,candidat,ancien,p=>false) && File.ReadAllText(cible)=="A",
                "restauration si le contrôle échoue");
            File.WriteAllText(candidat,"B");
            try{Installation.Remplacer(cible,candidat,ancien,p=>throw new IOException());}catch(IOException){}
            verifier(File.ReadAllText(cible)=="A","restauration en cas d’exception");
            File.WriteAllText(candidat,"B");
            verifier(Installation.Remplacer(cible,candidat,ancien,p=>File.ReadAllText(p)=="B") &&
                File.ReadAllText(cible)=="B" && !File.Exists(ancien),"remplacement validé");
        }finally{
            foreach(var chemin in new[]{cible,candidat,ancien})if(File.Exists(chemin))File.Delete(chemin);
            Directory.Delete(dir);
        }
    }
}
