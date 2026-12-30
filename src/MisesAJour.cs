// AMD Bug Reporter+ | Diffusion gratuite, revente interdite. Voir LICENSE.
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace AmdBugReporter
{
    internal sealed class MiseAJour
    {
        internal const string Archive="AMD-Bug-Reporter-Plus-Windows-x64.zip";
        internal const string Signature=Archive+".sig";
        internal const string Module="tnvmTnMyfmu9An9JpUDrSg0td9h8nd2XqxHkKVzhpNhmPxVhCfIdfU86S/oqotKNSJsLAJL1oLmAnQAYyhNnnojxmCdBr4aUq0tpOmnIpC2UzuOltufmVntArsvIEcM+RS5CSb089u+iRgtZfYATorNlZ3AGvsRB1JyLPgBNxBApe3z4eVkPGyBoXX6oFRI2nHfNBIqnaWGd6AO5+3I2UuQUx0za0Qj6P8DS8Uf1ZeO9LdH/aeZ+RITTWZ6CrBHOEj8kN7MnfQDkifOvWA69B/kG83VgbclNL7WP7BV0+Pe72rn5CbuLVk7d/SNISWNCzp+BbX9MMvf9mcMYwdjOP3O2jmIQTFbx5uMZIcML61Leisi8myLViX0C4OIQBnrh2gWaezgjSG/md7FUf95etH6qFEpmFHhBbdwwRKmmZqNM4OmSNdzlyIzYh78WS5GJwsEh/awGvhFH4yA9NWmB4jKvycJO06OFL0aDAlGtpLV09hvc69wbkPMSk6RdeddZ";
        const int TailleMax=16*1024*1024;
        internal readonly Version Version;
        internal readonly byte[] Binaire;
        MiseAJour(Version version,byte[] binaire){Version=version;Binaire=binaire;}

        [DataContract] sealed class Publication
        {
            [DataMember(IsRequired=true)] public string tag_name {get;set;}
            [DataMember(IsRequired=true)] public bool draft {get;set;}
            [DataMember(IsRequired=true)] public bool prerelease {get;set;}
        }

        internal static Version LireVersion(byte[] json, Version installee)
        {
            using var flux=new MemoryStream(json,false);
            var p=(Publication)new DataContractJsonSerializer(typeof(Publication)).ReadObject(flux);
            if(p.draft||p.prerelease)return null;
            var tag=p.tag_name;
            if(string.IsNullOrEmpty(tag)||tag.Length>20||tag[0]!='v'||
                !System.Version.TryParse(tag.Substring(1),out var version)||version.Revision!=-1||
                version.Build<0||version.Major>65534||version.Minor>65534||version.Build>65534||
                tag!="v"+version.ToString(3))throw new InvalidDataException();
            return version>installee?version:null;
        }

        internal static bool HotePermis(Uri uri)=>uri!=null && uri.IsAbsoluteUri &&
            uri.Scheme==Uri.UriSchemeHttps && uri.IsDefaultPort && uri.UserInfo.Length==0 &&
            uri.IdnHost is "api.github.com" or "github.com" or "release-assets.githubusercontent.com"
                or "objects.githubusercontent.com" or "github-releases.githubusercontent.com";

        internal static async Task<byte[]> LireFlux(Stream flux,int limite,CancellationToken annulation)
        {
            using var sortie=new MemoryStream();
            byte[] tampon=new byte[32768];
            int n;
            while((n=await flux.ReadAsync(tampon,0,tampon.Length,annulation).ConfigureAwait(false))>0){
                if(sortie.Length+n>limite)throw new InvalidDataException();
                sortie.Write(tampon,0,n);
            }
            return sortie.ToArray();
        }
        static async Task<byte[]> Lire(HttpClient client,Uri uri,int limite,CancellationToken annulation)
        {
            for(int i=0;i<5;i++){
                if(!HotePermis(uri))throw new InvalidDataException();
                using var rep=await client.GetAsync(uri,HttpCompletionOption.ResponseHeadersRead,annulation).ConfigureAwait(false);
                int statut=(int)rep.StatusCode;
                if(statut>=300 && statut<400 && rep.Headers.Location!=null){
                    uri=new Uri(uri,rep.Headers.Location);
                    continue;
                }
                var taille=rep.Content.Headers.ContentLength;
                if(rep.StatusCode!=HttpStatusCode.OK || taille>limite)throw new InvalidDataException();
                using var flux=await rep.Content.ReadAsStreamAsync().ConfigureAwait(false);
                using var stop=annulation.Register(flux.Dispose);
                var octets=await LireFlux(flux,limite,annulation).ConfigureAwait(false);
                if(taille.HasValue && taille.Value!=octets.Length)throw new EndOfStreamException();
                return octets;
            }
            throw new InvalidDataException();
        }
        public static async Task<MiseAJour> Chercher(Version installee,CancellationToken annulation)
        {
            using var delai=CancellationTokenSource.CreateLinkedTokenSource(annulation);
            delai.CancelAfter(TimeSpan.FromSeconds(60));
            // Le compilateur .NET Framework peut sélectionner d'anciens protocoles
            // par défaut. Confier le choix TLS à Windows et conserver la validation HTTPS.
            ServicePointManager.SecurityProtocol=SecurityProtocolType.SystemDefault;
            using var client=new HttpClient(new HttpClientHandler{
                UseCookies=false,UseDefaultCredentials=false,AllowAutoRedirect=false
            });
            client.DefaultRequestHeaders.UserAgent.ParseAdd("AMD-Bug-Reporter-Plus");
            var paquet=await Obtenir(installee,(url,max)=>Lire(client,new Uri(url),max,delai.Token),
                Convert.FromBase64String(Module)).ConfigureAwait(false);
            if(paquet!=null)Installation.VerifierVersion(paquet);
            return paquet;
        }

        internal static async Task<MiseAJour> Obtenir(Version installee,Func<string,int,Task<byte[]>> lire,byte[] module)
        {
            var json=await lire("https://api.github.com/repos/saliox/AMD-Bug-Reporter-Plus/releases/latest",524288).ConfigureAwait(false);
            var version=LireVersion(json,installee);
            if(version==null)return null;
            string lien=Panneau.Depot+"/releases/download/v"+version+"/"+Archive;
            byte[] sig=await lire(lien+".sig",512).ConfigureAwait(false);
            if(sig.Length!=module.Length)throw new InvalidDataException();
            byte[] zip=await lire(lien,TailleMax).ConfigureAwait(false);
            using var rsa=new RSACng();
            rsa.ImportParameters(new RSAParameters{Modulus=module,Exponent=new byte[]{1,0,1}});
            if(!rsa.VerifyData(zip,sig,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1))
                throw new InvalidDataException();
            // Ne jamais extraire une arborescence fournie par le réseau.
            using var contenu=new ZipArchive(new MemoryStream(zip,false),ZipArchiveMode.Read);
            string[] noms={Installation.Nom,"LICENSE","LISEZ-MOI.txt"};
            if(contenu.Entries.Count!=noms.Length||noms.Any(n=>contenu.GetEntry(n)==null)||
               contenu.Entries.Any(e=>e.Length<=0||e.Length>TailleMax))throw new InvalidDataException();
            var exe=contenu.GetEntry(noms[0]);
            using var entree=exe.Open();
            var octets=await LireFlux(entree,(int)exe.Length,CancellationToken.None).ConfigureAwait(false);
            if(octets.Length!=exe.Length)throw new InvalidDataException();
            return new MiseAJour(version,octets);
        }
    }

    // Seul le thread de la fenêtre modifie le calendrier ou la mise à jour en attente.
    internal sealed class Actualiseur:IDisposable
    {
        readonly Registre etat;
        readonly Func<bool> enregistrer;
        readonly Func<CancellationToken,Task<MiseAJour>> chercher;
        CancellationTokenSource operation;
        DateTime prochain=DateTime.UtcNow.AddSeconds(25);
        int erreurs;
        string message="updateHint";
        public event Action Changement;
        public bool Auto=>!etat.BloquerMisesAJour;
        public bool EnCours=>operation!=null;
        public MiseAJour Prete {get;private set;}
        public string Message=>Prete==null?Langue.T(!Auto && message=="updateHint"?"updateOff":message)
            :Langue.T(Auto?"updateReady":"updateManual",Prete.Version);
        internal Actualiseur(Registre profil,Func<bool> sauver,Func<CancellationToken,Task<MiseAJour>> source=null)
        {
            etat=profil;enregistrer=sauver;
            chercher=source??(ct=>MiseAJour.Chercher(new Version(Langue.Version),ct));
        }
        public bool Echeance(DateTime maintenant)=>Auto && !EnCours && Prete==null &&
            maintenant>=prochain && (etat.DerniereVerification>maintenant ||
            maintenant-etat.DerniereVerification>=TimeSpan.FromHours(24));
        public void Basculer(bool actif)
        {
            if(actif==Auto)return;
            etat.BloquerMisesAJour=!actif;
            if(!enregistrer()){etat.BloquerMisesAJour=actif;message="saveFail";}
            else {
                if(!actif){Dispose();Prete=null;}
                message="updateHint";prochain=DateTime.UtcNow;
            }
            Changement?.Invoke();
        }
        public async Task Verifier()
        {
            if(EnCours||Prete!=null)return;
            using var appel=new CancellationTokenSource();
            operation=appel;message="updateWorking";Changement?.Invoke();
            try{
                var resultat=await chercher(appel.Token);
                if(appel.IsCancellationRequested)return;
                erreurs=0;
                etat.DerniereVerification=DateTime.UtcNow;
                if(enregistrer()){Prete=resultat;message="updateOk";}
                else message="saveFail";
            } catch(Exception){
                if(appel.IsCancellationRequested)return;
                // Après une coupure, espacer les tentatives de 15 min à 6 h.
                prochain=DateTime.UtcNow.AddMinutes(Math.Min(360,15<<Math.Min(erreurs++,5)));
                message="updateFail";
            } finally{
                if(operation==appel){operation=null;Changement?.Invoke();}
            }
        }
        public void Dispose(){var courant=operation;operation=null;courant?.Cancel();}
    }
}
