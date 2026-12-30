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
    internal sealed class Brouillon
    {
        public string Jeu, Description, Etapes;
        public bool DiagnosticSeul;
        public bool PilotesAnterieurs { get; set; }
        public override string ToString()=>Jeu+Environment.NewLine+Description+Environment.NewLine+Etapes;
    }
    internal partial class Champs
    {
        const string Symptome="customComboBoxSymptomsBox", Pilote="DriverRegressionBox", Envoi="btnRestartSend";
        static readonly string[] Autres={"m_chkAMDRyzenMaster","checkBoxChipset","checkBoxAMDSmartAccessMemory","checkboxDIME","checkBoxSmartShiftMax"};
        [DllImport("user32.dll")] static extern IntPtr GetParent(IntPtr h);
        [DllImport("user32.dll")] static extern int GetDlgCtrlID(IntPtr h);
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
        void OptionsVides()
        {
            Exiger(IsWindowEnabled(fen)&&IsWindowVisible(fen),"Une boîte de dialogue AMD est déjà ouverte.");
            Exiger(!Autres.Any(Coche),"Une autre application AMD est sélectionnée.");
            Exiger(EstExemple(Lire("textBoxEmail")),"Adresse personnelle ou exemple AMD non reconnu.");
            Defaut("m_txtURLText","Saisissez une adresse url…","Enter a URL...","Enter URL...");
            Exiger(!Coche("checkBoxDataCopy")&&Index("customComboBoxPowerSupplyWattage")==-1,"Des options du formulaire ont changé.");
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
            var ptr=Marshal.StringToHGlobalUni(texte);
            try {Exiger(Msg(h,12,0,ptr)!=0,"Saisie AMD impossible • "+nom);}
            finally {Marshal.FreeHGlobal(ptr);}
        }
        void Selection(string nom,int index)
        {
            var h=Ctrl(nom);
            if(Index(nom)==index) return;
            Exiger(Msg(h,0x14e,index)==index,"Choix AMD indisponible • "+nom);
            // WinForms attend la notification CBN_SELCHANGE après CB_SETCURSEL.
            Msg(GetParent(h),0x111,(GetDlgCtrlID(h)&0xffff)|(1<<16),h);
        }
        int IndexParTexte(string nom,string expression)
        {
            var options=Choix(nom);
            int i=Array.FindIndex(options,s=>Regex.IsMatch(s,expression,RegexOptions.IgnoreCase));
            Exiger(i>=0,"Option AMD non reconnue • "+nom);
            return i;
        }
        int IndiceSymptome(Brouillon b)=>IndexParTexte(Symptome,b.DiagnosticSeul?@"^(Autre|Other)$":@"^Crash\s*/");
        int IndicePilote(Brouillon b)=>IndexParTexte(Pilote,b.PilotesAnterieurs?
            @"^(Pilotes actuels et précédents|Current and Previous Drivers)$":
            @"^(Pilote actuel|Current Driver)(\s*\(|$)");
        public void Remplir(Brouillon b)
        {
            Vide();
            var amd=Ctrl("checkBoxAMDSoftware");
            if(!Coche("checkBoxAMDSoftware")) Msg(amd,0xf5);
            Thread.Sleep(100);
            Ecrire("jeu",b.Jeu);
            Selection(Symptome,IndiceSymptome(b));
            Ecrire("textBoxDescription",b.Description);
            Ecrire("textBoxSteps",b.Etapes);
            Selection(Pilote,IndicePilote(b));
            AutomationElement.FromHandle(Ctrl(Pilote)).SetFocus();
            Thread.Sleep(350);
            VerifierBrouillon(b);
        }
        public void VerifierBrouillon(Brouillon b)
        {
            Exiger(Coche("checkBoxAMDSoftware"),"La case AMD Software n’est pas cochée.");
            Exiger(Lire("jeu")==b.Jeu,"L’application renseignée a changé.");
            Exiger(Lire("textBoxDescription")==b.Description,"La description renseignée a changé.");
            Exiger(Lire("textBoxSteps")==b.Etapes,"Les étapes renseignées ont changé.");
            Exiger(Index(Symptome)==IndiceSymptome(b) && Index(Pilote)==IndicePilote(b),"Les choix de la liste AMD ont changé.");
            OptionsVides();
        }
#if !TESTS
        InvokePattern CibleEnvoi()=>Accuse.Bouton(pid,Ctrl(Envoi),Envoi,"Envoyer le rapport","Send Report");
        public void VerifierAction(Brouillon b)
        {
            VerifierBrouillon(b);
            CibleEnvoi();
        }
        public Retour Envoyer(Process p,Brouillon b,Action avantClic,Func<bool> encoreAutorise)
        {
            VerifierAction(b);
            var delai=TimeSpan.FromSeconds(110);
            var chrono=Stopwatch.StartNew();
            return Accuse.Suivre(p,fen,avantClic,()=>{
                Exiger(Transmission.SessionDisponible(),"Session indisponible.");
                VerifierBrouillon(b);
                var cible=CibleEnvoi();
                Exiger(encoreAutorise() && chrono.Elapsed<delai && Transmission.SessionDisponible(),"Envoi interrompu.");
                cible.Invoke();
            },delai);
        }
#endif
    }
}
