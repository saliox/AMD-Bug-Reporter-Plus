// AMD Bug Reporter+ | Diffusion gratuite, revente interdite. Voir LICENSE.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;

namespace AmdBugReporter
{
    internal sealed class FormulaireOccupe:InvalidOperationException
    {
        public FormulaireOccupe():base("Un autre formulaire AMD est ouvert. En attente de sa fermeture."){}
    }

    internal static class Transmission
    {
        public static Statut Interpreter(string texte)=>Accuse.Etat(Accuse.Classer(texte));
        [DllImport("user32.dll")] static extern IntPtr OpenInputDesktop(uint flags,bool inherit,uint access);
        [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr desktop);
        public static bool SessionDisponible()
        {
            if(!Environment.UserInteractive)return false;
            var bureau=OpenInputDesktop(0,false,0x0100);
            if(bureau==IntPtr.Zero)return false;
            CloseDesktop(bureau);
            return true;
        }

        static bool Invite(Process p)
        {
            var root=AutomationElement.FromHandle(p.MainWindowHandle);
            if(root.Current.ProcessId!=p.Id || root.Current.Name!="AMD Bug Report Tool")return false;
            var enfants=root.FindAll(TreeScope.Descendants,Condition.TrueCondition).Cast<AutomationElement>().ToArray();
            if(enfants.Any(e=>e.Current.AutomationId=="btnRestartSend" || e.Current.ControlType==ControlType.Edit))return false;
            var boutons=enfants.Where(e=>e.Current.ProcessId==p.Id && e.Current.ControlType==ControlType.Button && e.Current.IsEnabled &&
                Regex.IsMatch(e.Current.Name??"",@"^(Report Issue|Report a problem|Signaler le problème|Signaler un problème|Signaler un bug)$",RegexOptions.IgnoreCase)).ToArray();
            if(boutons.Length!=1 || !enfants.Any(e=>e.Current.ControlType==ControlType.Text &&
                Regex.IsMatch(e.Current.Name??"", @"driver timeout|délai d.attente du pilote|dépassement du délai|driver has timed out",RegexOptions.IgnoreCase)))return false;
            ((InvokePattern)boutons[0].GetCurrentPattern(InvokePattern.Pattern)).Invoke();
            return true;
        }

        public static Process Preparer(Brouillon b,DateTime depuis,bool manuel=false)
        {
            var p=OutilAmd.Ouvrir();
            try
            {
                if(!manuel && p.StartTime.ToUniversalTime()<depuis.AddMinutes(-3))
                    throw new FormulaireOccupe();
                // Le lanceur officiel peut publier une fenêtre transitoire avant le formulaire.
                var attente=Stopwatch.StartNew();
                do {
                    Thread.Sleep(350);
                    p.Refresh();
                    if(p.HasExited)throw new InvalidOperationException("Fermeture de l’outil AMD pendant son ouverture.");
                }while((p.MainWindowHandle==IntPtr.Zero || p.MainWindowTitle!="AMD Bug Report Tool") && attente.ElapsedMilliseconds<12000);
                Thread.Sleep(1250);
                p.Refresh();
                if(Invite(p)){Thread.Sleep(1600);p.Refresh();}
                if(p.HasExited)throw new InvalidOperationException("Le formulaire AMD a été fermé.");
                new Champs(p).Remplir(b);
                return p;
            } catch {p.Dispose();throw;}
        }

        // La build du banc de tests exclut entièrement le clic d'envoi.
#if !TESTS
        public static Retour Envoyer(Process p,Brouillon b,Action avantClic,Func<bool> encoreAutorise)
        {
            if(p.HasExited || !OutilAmd.Signe(p.MainModule.FileName))throw new InvalidOperationException("Signature AMD non vérifiée.");
            p.Refresh();
            return new Champs(p).Envoyer(p,b,avantClic,encoreAutorise);
        }
#endif
    }
}
