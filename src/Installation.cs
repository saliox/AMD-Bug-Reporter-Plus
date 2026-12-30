// AMD Bug Reporter+ | Diffusion gratuite, revente interdite. Voir LICENSE.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Windows.Forms;

namespace AmdBugReporter
{
    internal static class Installation
    {
        internal const string Nom="AMD Bug Reporter+.exe";
        const string Prefixe="AMD-Bug-Reporter-Plus.maj-";
        const string AncienNom="Sentinelle.exe", AncienPrefixe="Sentinelle.maj-";
        const int Fonctionne=41;
        static string Dossier=>Path.GetDirectoryName(Application.ExecutablePath);
        static Version VersionLocale(string chemin,bool ancienneIdentite=false)
        {
            if((File.GetAttributes(chemin)&FileAttributes.ReparsePoint)!=0)throw new IOException();
            var info=FileVersionInfo.GetVersionInfo(chemin);
            bool normal=info.ProductName==Langue.Produit && info.OriginalFilename==Nom;
            bool ancien=ancienneIdentite && info.ProductName=="Sentinelle" && info.OriginalFilename==AncienNom;
            if((!normal && !ancien) || info.FilePrivatePart!=0)
                throw new InvalidDataException();
            return new Version(info.FileMajorPart,info.FileMinorPart,info.FileBuildPart);
        }
        static string Empreinte(Stream flux)
        {
            using var sha=SHA256.Create();
            return Convert.ToBase64String(sha.ComputeHash(flux));
        }
        static string Empreinte(string chemin)
        {
            using var f=File.OpenRead(chemin);
            return Empreinte(f);
        }
        static Process Lancer(string exe,string args)=>Process.Start(new ProcessStartInfo(exe,args){
            WorkingDirectory=Path.GetDirectoryName(exe),UseShellExecute=false,CreateNoWindow=true
        })??throw new IOException();

        // Keep the installed path for existing shortcuts and the Windows startup entry.
        internal static string PrefixePour(string nom) =>
            string.Equals(nom,Nom,StringComparison.OrdinalIgnoreCase)?Prefixe:
            string.Equals(nom,AncienNom,StringComparison.OrdinalIgnoreCase)?AncienPrefixe:null;

        internal static string CiblePour(string nom)
        {
            foreach(var prefixe in new[]{Prefixe,AncienPrefixe}){
                if(nom.Length==prefixe.Length+36 && nom.StartsWith(prefixe,StringComparison.Ordinal) &&
                   nom.EndsWith(".exe",StringComparison.Ordinal) &&
                   Guid.TryParseExact(nom.Substring(prefixe.Length,32),"N",out _))
                    return prefixe==Prefixe?Nom:AncienNom;
            }
            return null;
        }
        public static void Nettoyer()
        {
            try{
                var prefixe=PrefixePour(Path.GetFileName(Application.ExecutablePath));
                if(prefixe==null)return;
                foreach(var f in Directory.EnumerateFiles(Dossier,prefixe+"*.exe").Take(32))
                    if(CiblePour(Path.GetFileName(f))!=null && Empreinte(f)==Empreinte(Application.ExecutablePath))
                        File.Delete(f);
            }catch{/* Le programme de mise à jour est peut-être encore ouvert. */}
        }

        internal static void VerifierVersion(MiseAJour paquet)
        {
            string essai=Path.Combine(Path.GetTempPath(),"AMD-Bug-Reporter-Plus-"+Guid.NewGuid().ToString("N")+".tmp");
            var fichier=new FileStream(essai,FileMode.CreateNew,FileAccess.Write,FileShare.None);
            try{
                using(fichier)fichier.Write(paquet.Binaire,0,paquet.Binaire.Length);
                if(VersionLocale(essai)!=paquet.Version)throw new InvalidDataException();
            }finally{File.Delete(essai);}
        }

        // L'archive est déjà authentifiée. Garder le fichier vérifié en lecture seule
        // jusqu'au démarrage de l'auxiliaire. Aucun chemin n'est fourni par GitHub.
        public static void Preparer(MiseAJour paquet,bool relancer)
        {
            string actif=Application.ExecutablePath;
            var prefixe=PrefixePour(Path.GetFileName(actif));
            if(prefixe==null || VersionLocale(actif,true)>=paquet.Version || new Uri(actif).IsUnc)throw new IOException();
            string fichier=Path.Combine(Dossier,prefixe+Guid.NewGuid().ToString("N")+".exe");
            using(var sortie=new FileStream(fichier,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                sortie.Write(paquet.Binaire,0,paquet.Binaire.Length);
                sortie.Flush(true);
            }
            try{
                using var lecture=File.OpenRead(fichier);
                using var source=new MemoryStream(paquet.Binaire,false);
                if(Empreinte(lecture)!=Empreinte(source)||VersionLocale(fichier)!=paquet.Version)throw new InvalidDataException();
                using var parent=Process.GetCurrentProcess();
                using var fils=Lancer(fichier,"--appliquer "+parent.Id+" "+Empreinte(actif)+(relancer?" restart":" exit"));
            }catch{File.Delete(fichier);throw;}
        }

        internal static bool Remplacer(string cible,string nouveau,string sauvegarde,Func<string,bool> tester)
        {
            if(File.Exists(sauvegarde))throw new IOException();
            File.Replace(nouveau,cible,sauvegarde);
            bool ok=false;
            try{ok=tester(cible);}
            finally{
                if(!ok)File.Replace(sauvegarde,cible,null);
                else try{File.Delete(sauvegarde);}catch(IOException){}
            }
            return ok;
        }
        static bool Tester(string exe)
        {
            using var essai=Lancer(exe,"--controle-version");
            return essai.WaitForExit(20000) && essai.ExitCode==Fonctionne;
        }
        internal static int Controle()
        {
            try{
                using var tableau=new Tableau();
                return tableau.Handle!=IntPtr.Zero && Langue.Codes.All(code=>Langue.Cles(code).Count>0)
                    && typeof(Program).Assembly.GetManifestResourceInfo("AmdBugReporter.Licence")!=null ? Fonctionne : 1;
            }catch{return 1;}
        }
        internal static int Appliquer(string[] args)
        {
            var moi=Application.ExecutablePath;
            string cibleNom=CiblePour(Path.GetFileName(moi));
            if(cibleNom==null || args.Length!=4 ||
                !int.TryParse(args[1],out int pid)||pid<=0 || (args[3]!="restart" && args[3]!="exit"))return 2;
            string cible=Path.Combine(Dossier,cibleNom),copie=moi+".tmp",ancienne=moi+".bak";
            try{
                try{
                    using var parent=Process.GetProcessById(pid);
                    if(!parent.WaitForExit(45000))return 3;
                }catch(ArgumentException){/* Le processus est déjà fermé. */}
                if(VersionLocale(cible,true)>=VersionLocale(moi,cibleNom==AncienNom)||Empreinte(cible)!=args[2])return 4;
                File.Copy(moi,copie,false);
                if(Empreinte(copie)!=Empreinte(moi))return 5;
                bool ok=Remplacer(cible,copie,ancienne,Tester);
                if(args[3]=="restart")using(Lancer(cible,"")){}
                return ok?0:6;
            }catch{return 7;}
            finally{try{if(File.Exists(copie))File.Delete(copie);}catch{}}
        }
    }
}
