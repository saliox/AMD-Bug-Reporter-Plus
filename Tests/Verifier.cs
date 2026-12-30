// AMD Bug Reporter+ | Diffusion gratuite, revente interdite. Voir LICENSE.
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AmdBugReporter;

internal static class Verifier
{
    [MTAThread] static int Main(string[] args)
    {
        try {
            if(args.Length==1 && args[0]=="--github"){
                var active=new Version(Langue.Version);
                var resultat=MiseAJour.Chercher(active,CancellationToken.None).GetAwaiter().GetResult();
                Console.WriteLine(resultat==null?"OK • GitHub joignable, aucune version plus récente":"OK • mise à jour signée vérifiée");
                return 0;
            }
            if(args.Length==1 && args[0]=="--github-archive"){
                var paquet=MiseAJour.Chercher(new Version(0,0,0),CancellationToken.None).GetAwaiter().GetResult();
                if(paquet==null||paquet.Version.ToString()!=Langue.Version||!paquet.Binaire.SequenceEqual(
                   File.ReadAllBytes(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,Installation.Nom))))
                    throw new InvalidDataException();
                Console.WriteLine("OK • archive publique signée identique au programme compilé");
                return 0;
            }
            if(args.Length==2 && args[0]=="--archive"){
                var version=Langue.Version;
                var reponse=System.Text.Encoding.ASCII.GetBytes("{\"tag_name\":\"v"+version+"\",\"draft\":false,\"prerelease\":false}");
                var copie=MiseAJour.Obtenir(new Version(0,0,0),(url,max)=>Task.FromResult(
                    url.EndsWith("/latest")?reponse:File.ReadAllBytes(Path.Combine(args[1],url.EndsWith(".sig")?MiseAJour.Signature:MiseAJour.Archive))),
                    Convert.FromBase64String(MiseAJour.Module)).GetAwaiter().GetResult();
                Installation.VerifierVersion(copie);
                if(copie.Version.ToString()!=version||!copie.Binaire.SequenceEqual(File.ReadAllBytes(
                    Path.Combine(AppDomain.CurrentDomain.BaseDirectory,Installation.Nom))))throw new InvalidDataException();
                Console.WriteLine("OK • signature de publication et contenu du programme vérifiés");
                return 0;
            }
            System.Windows.Forms.Application.EnableVisualStyles();
            int n=0;
            Interface.Executer(Array.IndexOf(args,"--captures")>=0,(ok,nom)=>{
                if(!ok)throw new Exception("Échec • "+nom);
                n++;
            });
            Console.WriteLine("OK • "+n+" contrôles de fenêtres et de langues réussis");
            int maj=0;
            TestsMisesAJour.Executer((ok,nom)=>{
                if(!ok)throw new Exception("Échec • "+nom);
                maj++;
            }).GetAwaiter().GetResult();
            Console.WriteLine("OK • "+maj+" contrôles de mise à jour réussis");
            AutoTests.Executer();
            return 0;
        } catch(Exception e) {
            Console.Error.WriteLine(e.Message);
            if(args.Length==1 && args[0]=="--github"){
                for(var cause=e.InnerException;cause!=null;cause=cause.InnerException)
                    Console.Error.WriteLine(cause is System.Net.WebException web?web.Status.ToString():
                        cause.GetType().Name+" "+(cause is ArgumentException?cause.Message:""));
            }
            return 1;
        }
    }
}
