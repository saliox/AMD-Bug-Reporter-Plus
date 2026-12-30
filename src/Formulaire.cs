// AMD Bug Reporter+ | Diffusion gratuite, revente interdite. Voir LICENSE.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Automation;
using System.Text.RegularExpressions;

namespace AmdBugReporter
{
    internal enum Modele { Delai, Recuperation, Arret, Blocage, Application, Service, Ecran, Installation, Diagnostic }
    internal sealed class Brouillon
    {
        public string Jeu, Description, Etapes;
        public Modele Modele;
        public bool PiloteAConfirmer;
        public bool PilotesAnterieurs { get; set; }
        public override string ToString()=>Jeu+Environment.NewLine+Description+Environment.NewLine+Etapes;
    }
    internal partial class Champs
    {
        const string Symptome="customComboBoxSymptomsBox", Pilote="DriverRegressionBox", Alimentation="customComboBoxPowerSupplyWattage", Envoi="btnRestartSend";
        static readonly string[] Autres={"m_chkAMDRyzenMaster","checkBoxChipset","checkBoxAMDSmartAccessMemory","checkboxDIME","checkBoxSmartShiftMax"};
        static void Exiger(bool ok,string explication)
        {
            if(!ok) throw new InvalidOperationException(explication);
        }
        static bool EstExemple(string valeur)=>valeur=="" || Regex.IsMatch(valeur,@"^(john|joe|jon)\.?doe@(example|exemple|email|domain|mail|amd|contoso)\.com$",RegexOptions.IgnoreCase);
        static string Normal(string texte)=>texte.Replace('’','\'').Replace("…","...").Trim();
        void Defaut(string champ,params string[] exemples)
        {
            var texte=Normal(Lire(champ));
            Exiger(texte=="" || exemples.Any(ex=>Normal(ex)==texte),"Saisie existante ou champ AMD inconnu • "+champ);
        }
        int Index(string nom)=>Msg(Ctrl(nom),0x147);
        bool Coche(string nom)
        {
            var motif=(TogglePattern)AutomationElement.FromHandle(Ctrl(nom)).GetCurrentPattern(TogglePattern.Pattern);
            var etat=motif.Current.ToggleState;
            Exiger(etat!=ToggleState.Indeterminate,"Sélection AMD ambiguë.");
            return etat==ToggleState.On;
        }
        public void Vide()
        {
            Defaut("jeu","Veuillez sélectionner l’application ou le jeu qui a été touché.","Please select the affected game or application.");
            Defaut("textBoxDescription","Veuillez fournir un bref résumé du problème que vous avez rencontré.","Please provide a brief summary of the issue you are experiencing.");
            Defaut("textBoxSteps","Veuillez fournir les étapes permettant de reproduire le problème, ou une explication de ce que vous faisiez quand le problème s’est produit.","Please provide steps to reproduce the issue, or an explanation of what you were doing when the issue occurred.");
            Exiger(Index(Symptome)==-1 && Index(Pilote)<=0,"Le formulaire AMD a déjà été modifié.");
            OptionsVides();
        }
        int AlimentationInconnue()
        {
            var choix=Choix(Alimentation);
            var inconnus=Enumerable.Range(0,choix.Length).Where(i=>Regex.IsMatch(choix[i].Trim(),
                @"^(Non disponible|Not available|Unknown|N/A)$", RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)).ToArray();
            return inconnus.Length==1?inconnus[0]:-1;
        }
        void OptionsVides(bool prepare=false)
        {
            Exiger(IsWindowEnabled(fen)&&IsWindowVisible(fen),"Une boîte de dialogue AMD est déjà ouverte.");
            Exiger(!Autres.Any(Coche),"Une autre application AMD est sélectionnée.");
            Exiger(EstExemple(Lire("textBoxEmail")),"Adresse personnelle ou exemple AMD non reconnu.");
            Defaut("m_txtURLText","Saisissez une adresse url…","Enter a URL...","Enter URL...");
            Exiger(!Coche("checkBoxDataCopy")&&Index(Alimentation)==(prepare?AlimentationInconnue():-1),"Des options du formulaire ont changé.");
            // Les liens et pièces ajoutés par l’utilisateur créent des contrôles supplémentaires.
            var racine=AutomationElement.FromHandle(fen);
            foreach(AutomationElement e in racine.FindAll(TreeScope.Descendants,Condition.TrueCondition))
            {
                var a=e.Current;
                if(a.ControlType==ControlType.Hyperlink && a.AutomationId!="linkLabelEula")
                    throw new InvalidOperationException("Lien déjà présent dans le formulaire.");
                if(a.ControlType==ControlType.Button && a.NativeWindowHandle!=0 &&
                   !new[]{"btnRestartSend","btnCloseNoSend","m_btnAddAnAttachment","m_btnLinkOptional","buttonClose","buttonMin","buttonIcon"}.Contains(a.AutomationId))
                    throw new InvalidOperationException("Bouton supplémentaire dans le formulaire.");
                if(a.ControlType==ControlType.Text && Regex.IsMatch(a.Name??"", @"https?://|\.(png|jpe?g|bmp|txt|zip|log|dmp)\b",RegexOptions.IgnoreCase) && a.AutomationId!="checkBoxDataCopy")
                    throw new InvalidOperationException("Pièce ou lien déjà présent.");
            }
            Exiger(new[]{"Envoyer le rapport","Send Report"}.Contains(Lire(Envoi),StringComparer.OrdinalIgnoreCase) && IsWindowEnabled(Ctrl(Envoi)) && IsWindowVisible(Ctrl(Envoi)),"Impossible de valider le bouton d’envoi AMD.");
        }
        void Ecrire(string nom,string texte)
        {
            var h=Ctrl(nom);
            Exiger(IsWindowEnabled(h),"Le champ AMD est indisponible • "+nom);
            // Activation du champ pour permettre à WinForms de retirer le texte d’aide.
            AutomationElement.FromHandle(h).SetFocus();
            Exiger(!string.IsNullOrWhiteSpace(texte) && texte.IndexOf('\0')<0,"Texte AMD invalide.");
            // The custom application field handles keyboard events. Keep input
            // scoped to this editor and never type a control key into the form.
            Msg(h,0xB1,0,new IntPtr(-1)); // EM_SETSEL
            if(texte.Length<=1200 && texte.All(c=>!char.IsControl(c) && !char.IsSurrogate(c))){
                foreach(char c in texte){
                    Msg(h,0x100,0xE7,new IntPtr(1)); // VK_PACKET
                    Msg(h,0x102,c,new IntPtr(1)); // WM_CHAR
                    Msg(h,0x101,0xE7,new IntPtr(unchecked((int)0xc0000001)));
                }
            }else{
                var ptr=Marshal.StringToHGlobalUni(texte);
                try {Msg(h,0xC2,1,ptr);} // EM_REPLACESEL
                finally {Marshal.FreeHGlobal(ptr);}
            }
            Exiger(Lire(nom)==texte,"Saisie AMD non validée • "+nom);
        }
        void Selection(string nom,int index)
        {
            var h=Ctrl(nom);
            var liste=AutomationElement.FromHandle(h);
            Exiger(index>=0 && index<Msg(h,0x146) && IsWindowEnabled(h) && IsWindowVisible(h)
                && liste.Current.ControlType==ControlType.ComboBox && Msg(h,0x157)==0,"Choix AMD indisponible • "+nom);
            // Even a correct CB_GETCURSEL can leave AMD's placeholder active.
            // Focus the list and let the native control commit the final choice.
            // AMD scrolls the panel asynchronously when a list is below the fold.
            // Only focus can be retried here. No keys are sent until it settles.
            for(int i=0;i<3;i++){
                liste.SetFocus();
                Thread.Sleep(120);
                if(liste.Current.HasKeyboardFocus)break;
            }
            Exiger(liste.Current.HasKeyboardFocus && Msg(h,0x157)==0,"Liste AMD inactive • "+nom);
            int avant=index-1;
            Exiger(Msg(h,0x14e,avant)==avant && Index(nom)==avant,"Choix AMD indisponible • "+nom);
            int touche=index==0?0x24:0x28; // Home or Down, targeted only at this control
            Msg(h,0x100,touche);
            Msg(h,0x101,touche);
            Exiger(Index(nom)==index && Msg(h,0x157)==0,"Choix AMD modifié • "+nom);
        }
        int IndexParTexte(string nom,string expression)
        {
            var options=Choix(nom);
            var indices=Enumerable.Range(0,options.Length).Where(i=>Regex.IsMatch(options[i],expression,
                RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)).ToArray();
            Exiger(indices.Length==1,"Option AMD absente ou ambiguë • "+nom);
            return indices[0];
        }
        internal static int ChoisirSymptome(Modele modele,string[] options)
        {
            string motif=modele switch{
                Modele.Application=>@"^(Le jeu ne se charge pas|Game (does not|fails to|will not|won.t) (load|launch|start)|Application Error)\b",
                Modele.Service=>@"^(Fonctionnalité du logiciel incorrecte|Incorrect Software Functionality|Software Feature Not Working)\b",
                Modele.Installation=>@"^(Erreur d.installation|Installation|Install\s*/|Install Failure)\b",
                Modele.Diagnostic=>@"^(Autre|Other)$",
                _=>@"^Crash\s*/"
            };
            int Unique(string expression){
                var match=Enumerable.Range(0,options.Length).Where(i=>Regex.IsMatch(options[i].Trim(),expression,
                    RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)).ToArray();
                if(match.Length>1)throw new InvalidOperationException("Plusieurs symptômes AMD possibles.");
                return match.Length==1?match[0]:-1;
            }
            int choix=Unique(motif);
            if(choix<0 && modele==Modele.Application)choix=Unique(@"^Crash\s*/");
            if(choix<0)choix=Unique(@"^(Autre|Other)$");
            Exiger(choix>=0,"Symptôme AMD non reconnu.");
            return choix;
        }
        int IndiceSymptome(Brouillon b)=>ChoisirSymptome(b.Modele,Choix(Symptome));
        int IndicePilote(Brouillon b)=>IndexParTexte(Pilote,b.PilotesAnterieurs?
            @"^(Pilotes actuels et précédents|Current and Previous Drivers)$":
            @"^(Pilote actuel|Current Driver)(\s*\(|$)");
        public void Remplir(Brouillon b)
        {
            Vide();
            var amd=Ctrl("checkBoxAMDSoftware");
            if(!Coche("checkBoxAMDSoftware")) Msg(amd,0xf5);
            Thread.Sleep(100);
            int symptome=IndiceSymptome(b),pilote=b.PiloteAConfirmer?-1:IndicePilote(b);
            ChoisirAutre();
            RenseignerNom(b.Jeu);
            Selection(Symptome,symptome);
            Ecrire("textBoxDescription",b.Description);
            Ecrire("textBoxSteps",b.Etapes);
            if(pilote>=0)Selection(Pilote,pilote);
            int inconnue=AlimentationInconnue();
            if(inconnue>=0)Selection(Alimentation,inconnue);
            AutomationElement.FromHandle(Ctrl("textBoxSteps")).SetFocus();
            Thread.Sleep(350);
            VerifierBrouillon(b);
        }
        public void VerifierBrouillon(Brouillon b)
        {
            Exiger(Coche("checkBoxAMDSoftware"),"La case AMD Software n’est pas cochée.");
            VerifierNom(b.Jeu);
            Exiger(Lire("textBoxDescription")==b.Description,"La description renseignée a changé.");
            Exiger(Lire("textBoxSteps")==b.Etapes,"Les étapes renseignées ont changé.");
            Exiger(Index(Symptome)==IndiceSymptome(b) && (b.PiloteAConfirmer || Index(Pilote)==IndicePilote(b)),"Les choix de la liste AMD ont changé.");
            OptionsVides(true);
        }
        internal Retour BilanFinal(Retour resultat,Brouillon b)
        {
            if(resultat!=Retour.Inconnu)return resultat;
            try {
                VerifierBrouillon(b);
                var dernier=Accuse.Lire(pid,fen,out _);
                return dernier==Retour.Inconnu?Retour.BrouillonOuvert:dernier;
            } catch(InvalidOperationException){return resultat;}
              catch(ElementNotAvailableException){return resultat;}
              catch(COMException){return resultat;}
              catch(ArgumentException){return resultat;}
        }
        internal void ValiderBouton(IntPtr h)
        {
#if TESTS
            Exiger(pid==Process.GetCurrentProcess().Id,"Banc local uniquement.");
#endif
            Verifier(h);
            var bouton=AutomationElement.FromHandle(h);
            Exiger(bouton.Current.ControlType==ControlType.Button && bouton.Current.ProcessId==pid &&
                bouton.Current.HasKeyboardFocus && IsWindowVisible(h) && IsWindowEnabled(h),"Bouton inactif.");
            // Space is delivered to this verified button alone. Never invoke a second action.
            Msg(h,0x100,0x20,new IntPtr(0x390001));
            Msg(h,0x101,0x20,new IntPtr(unchecked((int)0xc0390001)));
        }
#if !TESTS
        InvokePattern CibleEnvoi()=>Accuse.Bouton(pid,Ctrl(Envoi),Envoi,"Envoyer le rapport","Send Report");
        public void VerifierAction(Brouillon b)
        {
            Exiger(!b.PiloteAConfirmer,"Historique du pilote à confirmer.");
            VerifierBrouillon(b);
            CibleEnvoi();
        }
        public Retour Envoyer(Process p,Brouillon b,Action avantClic,Func<bool> encoreAutorise)
        {
            VerifierAction(b);
            var delai=TimeSpan.FromSeconds(110);
            var chrono=Stopwatch.StartNew();
            var resultat=Accuse.Suivre(p,fen,avantClic,()=>{
                Exiger(Transmission.SessionDisponible(),"Session indisponible.");
                var h=Ctrl(Envoi);
                AutomationElement.FromHandle(h).SetFocus();
                VerifierAction(b);
                Exiger(encoreAutorise() && chrono.Elapsed<delai && Transmission.SessionDisponible(),"Envoi interrompu.");
                ValiderBouton(h);
            },delai);
            return BilanFinal(resultat,b);
        }
#endif
    }
}
