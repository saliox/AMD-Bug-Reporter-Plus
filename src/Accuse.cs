// AMD Bug Reporter+ | Diffusion gratuite, revente interdite. Voir LICENSE.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace AmdBugReporter
{
    internal enum Retour { Inconnu, Traitement, Reussi, Saisie, Refuse, NonEnvoye, Ferme, ActionIncertaine, Dialogue, BrouillonOuvert }

    internal static class Accuse
    {
        public static Statut Etat(Retour retour)=>retour switch{
            Retour.Reussi=>Statut.Confirme,
            Retour.NonEnvoye or Retour.Refuse or Retour.Saisie=>Statut.Echec,
            _=>Statut.Demande
        };
        public static void Consigner(Rapport r,Retour retour)
        {
            r.Etat=Etat(retour);
            r.Note=Note(retour);
            r.CodeNote=retour switch{
                Retour.Reussi=>"confirmedNote",Retour.NonEnvoye=>"notSent",
                Retour.BrouillonOuvert=>"draftOpen",Retour.Saisie=>"formCheck",
                Retour.Traitement=>"processing",_=>"noRetry"
            };
        }
        public static string Note(Retour retour)=>retour switch{
            Retour.BrouillonOuvert=>"Le brouillon AMD reste ouvert sans confirmation. Aucun renvoi automatique.",
            Retour.Reussi=>"L’outil AMD a confirmé l’envoi.",
            Retour.NonEnvoye=>"AMD indique que le rapport n’a pas été envoyé. Renvoi automatique bloqué.",
            Retour.Refuse=>"L’outil AMD signale un échec. Aucun renvoi automatique.",
            Retour.Saisie=>"AMD demande de vérifier le formulaire. Aucun renvoi automatique.",
            Retour.Ferme=>"Outil AMD fermé sans confirmation. Aucun renvoi automatique.",
            Retour.Dialogue=>"Une fenêtre AMD attend une réponse. Vérifie-la avant toute action.",
            Retour.Traitement=>"Traitement détecté sans confirmation finale. Aucun renvoi automatique.",
            Retour.ActionIncertaine=>"Action du bouton incertaine. Renvoi automatique bloqué.",
            _=>"Aucune confirmation explicite d’AMD. Renvoi automatique bloqué."
        };

        // Uniquement les libellés de statut. Ni texte des saisies ni contenu du paquet AMD dans le journal.
        public static Retour Classer(string texte)
        {
            if(string.IsNullOrWhiteSpace(texte) || texte.Length>4096)return Retour.Inconnu;
            string s=Regex.Replace(texte.ToLowerInvariant().Normalize(NormalizationForm.FormD),@"\p{Mn}","");
            s=Regex.Replace(s,@"[^a-z0-9]+"," ").Trim();
            if(Regex.IsMatch(s,@"^ce champs? est obligatoire$|^this field is required$"))return Retour.Saisie;
            if(Regex.IsMatch(s,@"^envoi de votre rapport de bug$|^recuperation des informations sur le systeme( ceci peut prendre un moment)?$"))return Retour.Traitement;
            if(s=="veuillez verifier votre connexion internet et reessayer")return Retour.Refuse;
            if(Regex.IsMatch(s,@"\b(pas (encore |pu )?ete (envoye|soumis|transmis)|non envoye|not (yet )?(been )?(sent|submitted|received)|hasn t (yet )?been (sent|submitted)|wasn t (sent|submitted))\b"))return Retour.NonEnvoye;
            if(Regex.IsMatch(s,@"\b(impossible d (envoyer|expedier)|impossible de (soumettre|transmettre|se connecter)|pas pu (envoyer|soumettre|transmettre)|echec (de |du |l )?(l )?(envoi|transfert|telechargement)|erreur (lors|de connexion|d envoi|reseau|s est produite)|failed to (send|submit|upload)|could not (be )?(sent|submitted|send|submit|upload)|unable to (submit|send|upload|connect)|submission failed|upload failed|rejected|refuse par amd|delivery timed out|network error|error (while|sending|submitting))\b"))return Retour.Refuse;
            if(Regex.IsMatch(s,@"\b(champs? (requis|invalide|obligatoire|manquant)s?|veuillez (corriger|verifier les champs|remplir les champs)|required fields?|please (correct|fill in all|complete all))\b"))return Retour.Saisie;
            if(Regex.IsMatch(s,@"\b(envoi (du rapport )?en cours|transmission en cours|sending (your |the )?(bug )?report|submitting (your |the )?(bug )?report|upload in progress)\b"))return Retour.Traitement;
            // Une consigne, une condition ou une négation ne vaut jamais accusé de réception.
            if(texte.Contains("?") || Regex.IsMatch(s,@"\b(si|lorsque|fois que|quand|if|when|once|not|never|pas|jamais|aucun|aucune|sans|echec|failed|error|erreur|unsuccessful|unable|cannot|couldn t|didn t|hasn t|wasn t|no report|not yet)\b"))return Retour.Inconnu;
            if(Regex.IsMatch(s,@"\b(previous|prior|last|yesterday|earlier|old|ancien|precedent|hier|auparavant|exemple|example|simulation|demo)\b"))return Retour.Inconnu;
            if(s=="les details de votre probleme ont ete transmis a amd pour etre etudies" ||
               s=="merci d avoir envoye votre rapport de bug")return Retour.Reussi;
            if(Regex.IsMatch(s,@"^(merci )?(votre |le )rapport (de (bug|bogue|probleme|diagnostic) )?a (bien )?ete (envoye|soumis|transmis)( merci( pour votre (aide|participation))?)?$"))return Retour.Reussi;
            if(Regex.IsMatch(s,@"^((votre |le )?rapport (de (bug|probleme|bogue|diagnostic|plantage) )?a (bien |correctement )?ete (bien |correctement |avec succes )?(envoye|transmis|soumis) (a amd|avec succes)|rapport (de (bug|bogue|probleme) )?(envoye|soumis|transmis) avec succes|nous avons (bien )?recu votre rapport|amd a (bien )?recu votre rapport)$") ||
               Regex.IsMatch(s,@"^((your |the )?(bug )?report (has been |was )?(successfully (sent|submitted|uploaded)|(sent|submitted|uploaded) (to amd|successfully))|successfully (sent|submitted|uploaded) (your |the )?(bug )?report|we (have |ve )?(successfully )?received your (bug )?report|amd (has )?received your (bug )?report)$") ||
               Regex.IsMatch(s,@"^(rapport (de (bug|bogue|probleme) )?(envoye|soumis|transmis) a amd|your (bug )?report has been (sent|submitted|received))$"))
                return Retour.Reussi;
            return Retour.Inconnu;
        }

        delegate bool Fenetre(IntPtr hwnd,IntPtr data);
        [DllImport("user32.dll")] static extern bool EnumWindows(Fenetre f,IntPtr data);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr hwnd);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out int pid);
        public static List<IntPtr> Fenetres(int pid)
        {
            var liste=new List<IntPtr>();
            if(!EnumWindows((h,z)=>{
                if(GetWindowThreadProcessId(h,out int proc)!=0 && proc==pid && IsWindowVisible(h))liste.Add(h);
                return true;
            },IntPtr.Zero))throw new InvalidOperationException("Impossible de vérifier les fenêtres AMD.");
            return liste.OrderByDescending(h=>IsWindowEnabled(h)).ToList();
        }
        static readonly Condition Libelles=new OrCondition(
            new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Text),
            new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Window),
            new PropertyCondition(AutomationElement.AutomationIdProperty,"m_lblCDContentText"));
        static Retour EtatFenetre(AutomationElement.AutomationElementInformation a)
        {
            // The official tool embeds its progress page as a nested WinForms
            // window. Its readout is an edit control, never proof of delivery.
            if(a.ControlType==ControlType.Window && a.Name=="SendingReportForm")return Retour.Traitement;
            return Classer(a.Name);
        }
        public static Retour Lire(int pid,IntPtr principale,out IntPtr reponse)
        {
            reponse=IntPtr.Zero;
            var bilan=Retour.Inconnu;
            foreach(var h in Fenetres(pid))
            {
                if(!IsWindowEnabled(h))continue;
                var fen=AutomationElement.FromHandle(h);
                if(fen.Current.ProcessId!=pid)continue;
                // WinForms expose aussi un petit contrôle auxiliaire sans titre ni bouton.
                // Ses éventuels libellés restent examinés, sa seule présence ne bloque rien.
                if(h!=principale && bilan==Retour.Inconnu){
                    var rect=fen.Current.BoundingRectangle;
                    if(fen.Current.ControlType==ControlType.Window || !string.IsNullOrEmpty(fen.Current.Name) ||
                        (rect.Width>=20 && rect.Height>=20) ||
                        fen.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button))!=null)
                        bilan=Retour.Dialogue;
                }
                foreach(var e in new[]{fen}.Concat(fen.FindAll(TreeScope.Descendants,Libelles).Cast<AutomationElement>()))
                {
                    var a=e.Current;
                    if(a.ProcessId!=pid || a.ControlType==ControlType.Edit || a.ControlType==ControlType.Button)continue;
                    if(a.NativeWindowHandle!=0 ? !IsWindowVisible(new IntPtr(a.NativeWindowHandle)) : a.IsOffscreen)continue;
                    var r=EtatFenetre(a);
                    if(Etat(r)==Statut.Echec){reponse=h;return r;}
                    if(r==Retour.Reussi || (r==Retour.Traitement && bilan!=Retour.Reussi)){reponse=h;bilan=r;}
                }
            }
            return bilan;
        }
        public static InvokePattern Bouton(int pid,IntPtr h,string id,params string[] noms)
        {
#if TESTS
            if(Process.GetCurrentProcess().Id!=pid)throw new InvalidOperationException("Banc local uniquement.");
#endif
            var e=AutomationElement.FromHandle(h);
            var a=e.Current;
            if(a.ProcessId!=pid || a.AutomationId!=id || a.ControlType!=ControlType.Button ||
                !noms.Contains(a.Name,StringComparer.OrdinalIgnoreCase) || !a.IsEnabled ||
                !IsWindowVisible(h) || !IsWindowEnabled(h) || !e.TryGetCurrentPattern(InvokePattern.Pattern,out object motif))
                throw new InvalidOperationException("Action du bouton non vérifiable.");
            return (InvokePattern)motif;
        }
        // Invoke peut rester bloqué pendant toute la durée d'une boîte modale.
        // On observe donc en parallèle sans jamais appeler une deuxième action d'envoi.
        public static Retour Suivre(Process p,IntPtr principale,Action reserver,Action agir,TimeSpan limite)
        {
            int pid=p.Id;
            if(p.HasExited || !IsWindowEnabled(principale) || !IsWindowVisible(principale) ||
               Lire(pid,principale,out _)!=Retour.Inconnu)
                throw new InvalidOperationException("Une réponse ou une fenêtre AMD est déjà présente.");
            reserver();
            var sw=Stopwatch.StartNew();
            int lance=0;
            var action=Task.Factory.StartNew(()=>{
                try {
                    if(sw.Elapsed>=limite || p.HasExited || !IsWindowEnabled(principale))return false;
                    Interlocked.Exchange(ref lance,1);
                    agir();
                    return true;
                }catch{return false;}
            },CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);
            var resultat=Retour.Inconnu;
            var fin=limite;
            var fenetreAbsente=TimeSpan.Zero;
            do
            {
                if(p.HasExited)return Retour.Ferme;
                try
                {
                    if(Volatile.Read(ref lance)==1){
                        var r=Lire(pid,principale,out var h);
                        if(Etat(r)!=Statut.Demande){
#if !TESTS
                            if(r==Retour.Reussi)FermerAccuse(pid,h);
#endif
                            return r;
                        }
                        if(r==Retour.Inconnu && !IsWindow(principale)){
                            if(fenetreAbsente==TimeSpan.Zero)fenetreAbsente=sw.Elapsed;
                            if(sw.Elapsed-fenetreAbsente>TimeSpan.FromSeconds(2))return Retour.Ferme;
                        } else fenetreAbsente=TimeSpan.Zero;
                        if(r!=Retour.Inconnu)resultat=r;
                        // The Windows consent dialog can stay open longer than the
                        // initial timeout. Extend observation only, never the action.
                        if(r==Retour.Traitement && limite==TimeSpan.FromSeconds(110))
                            fin=TimeSpan.FromMinutes(6);
                    }
                }
                catch(ElementNotAvailableException){}
                catch(InvalidOperationException){}
                catch(ArgumentException){}
                catch(COMException){}
                // Même si Windows signale une erreur après l'invocation, AMD peut encore répondre.
                if(action.IsCompleted && !action.Result && Volatile.Read(ref lance)==0)return Retour.ActionIncertaine;
                Thread.Sleep(180);
            }while(sw.Elapsed<fin);
            if(!IsWindow(principale) && resultat==Retour.Inconnu)return Retour.Ferme;
            if(action.IsCompleted && !action.Result && resultat==Retour.Inconnu)return Retour.ActionIncertaine;
            return resultat;
        }
#if !TESTS
        static void FermerAccuse(int pid,IntPtr h)
        {
            // Un seul acquittement explicite. Aucun bouton générique de fermeture ou de renvoi.
            try {
                var fen=AutomationElement.FromHandle(h);
                var boutons=fen.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button))
                    .Cast<AutomationElement>().Where(x=>x.Current.ProcessId==pid && !x.Current.IsOffscreen && x.Current.IsEnabled).ToArray();
                if(boutons.Length==1 && Regex.IsMatch(boutons[0].Current.Name??"",@"^(OK|Terminé|Done)$",RegexOptions.IgnoreCase))
                    ((InvokePattern)boutons[0].GetCurrentPattern(InvokePattern.Pattern)).Invoke();
            } catch {}
        }
#endif
    }
}
