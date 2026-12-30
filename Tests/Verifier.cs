// Sentinelle | Diffusion gratuite, revente interdite. Voir LICENSE.
using System;
using Sentinelle;

internal static class Verifier
{
    [MTAThread] static int Main(string[] args)
    {
        try {
            System.Windows.Forms.Application.EnableVisualStyles();
            int n=0;
            Interface.Executer(Array.IndexOf(args,"--captures")>=0,(ok,nom)=>{
                if(!ok)throw new Exception("Échec • "+nom);
                n++;
            });
            Console.WriteLine("OK • "+n+" contrôles de fenêtre réussis");
            AutoTests.Executer();
            return 0;
        } catch(Exception e) {
            Console.Error.WriteLine(e.Message);
            return 1;
        }
    }
}
