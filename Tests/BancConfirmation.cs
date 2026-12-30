// AMD Bug Reporter+ | Diffusion gratuite, revente interdite. Voir LICENSE.
using System;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;
using AmdBugReporter;

// Faux formulaire dans ce seul processus. Aucun démarrage ni interaction avec un outil AMD.
internal static class BancConfirmation
{
    sealed class Fenetre:Form
    {
        public Fenetre(string titre)
        {
            Text=titre; ShowInTaskbar=false; Opacity=0; Width=520;Height=150;
            StartPosition=FormStartPosition.Manual;Left=30;Top=30;
        }
        protected override bool ShowWithoutActivation=>true;
    }
    public static void Executer(Action<bool,string> verifier)
    {
        Saisie(verifier);
        Cas("Votre rapport a été envoyé à AMD.",Retour.Reussi,verifier);
        Cas("Les détails de votre problème ont été transmis à AMD pour être étudiés.",Retour.Reussi,verifier);
        Cas("Ce champs est obligatoire.",Retour.Saisie,verifier);
        Cas("Merci d’avoir envoyé votre rapport de bug.",Retour.Reussi,verifier);
        Cas("Votre rapport n’a pas encore été envoyé à AMD.",Retour.NonEnvoye,verifier);
        Cas("Veuillez corriger les champs requis.",Retour.Saisie,verifier);
        Cas("Failed to submit your report.",Retour.Refuse,verifier);
        Cas("Merci pour votre temps.",Retour.Dialogue,verifier);
        Cas("SendingReportForm",Retour.Traitement,verifier);
        Cas("",Retour.Inconnu,verifier);
        Cas("fermer",Retour.Ferme,verifier);
        Cas("réservation",Retour.Inconnu,verifier);
        Cas("ancien",Retour.Inconnu,verifier);
    }
    static void Saisie(Action<bool,string> verifier)
    {
        using var pret=new ManualResetEventSlim();
        int validations=0,envois=0,choixActifs=0,frappes=0,relachements=0;
        bool edites=false;
        int touchesDescription=0,touchesEtapes=0;
        IntPtr fen=IntPtr.Zero,testBouton=IntPtr.Zero;
        Form formulaire=null;
        var thread=new Thread(()=>{
            using var f=new Fenetre("AMD Bug Report Tool"){Height=720};
            formulaire=f;
            void Ajouter(Control controle,string nom){
                controle.Name=nom;controle.Dock=DockStyle.Top;f.Controls.Add(controle);
            }
            foreach(var nom in new[]{"checkBoxAMDSoftware","m_chkAMDRyzenMaster","checkBoxChipset","checkBoxAMDSmartAccessMemory",
                "checkboxDIME","checkBoxSmartShiftMax","checkBoxDataCopy"})Ajouter(new CheckBox(),nom);
            var application=new Panel{Height=30};Ajouter(application,"comboBoxAffectedApplication");
            var recherche=new TextBox{Dock=DockStyle.Left,Width=340};
            application.Controls.Add(recherche);
            var choix=new ListBox{Height=52,Visible=false};
            choix.Items.AddRange(new[]{"Other Application","Sample"});
            Ajouter(choix,"listeApplications");
            var jeu=new TextBox{Visible=false,Text="Please enter the name of the affected application."};
            Ajouter(jeu,"textBoxAffectedApps");
            application.MouseDown+=(s,e)=>choix.Visible=true;
            choix.MouseDown+=(s,e)=>{
                if(choix.IndexFromPoint(e.Location)!=0)return;
                recherche.Text="Other Application";choix.Visible=false;jeu.Visible=true;
            };
            jeu.KeyPress+=(s,e)=>Interlocked.Increment(ref frappes);
            jeu.KeyUp+=(s,e)=>Interlocked.Increment(ref relachements);
            var description=new TextBox();Ajouter(description,"textBoxDescription");
            var etapes=new RichTextBox{Height=50};Ajouter(etapes,"textBoxSteps");
            description.KeyUp+=(s,e)=>Interlocked.Increment(ref touchesDescription);
            etapes.KeyUp+=(s,e)=>Interlocked.Increment(ref touchesEtapes);
            Ajouter(new TextBox(),"textBoxEmail");Ajouter(new TextBox(),"m_txtURLText");
            ComboBox Liste(string nom,params string[] items){
                var c=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};
                c.Items.AddRange(items);Ajouter(c,nom);
                c.SelectionChangeCommitted+=(s,e)=>{
                    Interlocked.Increment(ref validations);
                    if(c.Focused && !c.DroppedDown && c.SelectedIndex>=0)
                        Interlocked.Increment(ref choixActifs);
                };
                return c;
            }
            Liste("customComboBoxPowerSupplyWattage","300 W","500 W","Non disponible");
            Liste("customComboBoxSymptomsBox","Other","Crash / Hang");
            Liste("DriverRegressionBox","Current Driver","Current and Previous Drivers").SelectedIndex=0;
            var bouton=new Button{Text="Send Report"};Ajouter(bouton,"btnRestartSend");
            bouton.Click+=(s,e)=>Interlocked.Increment(ref envois);
            f.Shown+=(s,e)=>{fen=f.Handle;testBouton=bouton.Handle;pret.Set();};
            f.FormClosing+=(s,e)=>edites=jeu.Modified && description.Modified && etapes.Modified;
            Application.Run(f);
        }){IsBackground=true};
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        try{
            verifier(pret.Wait(4000),"formulaire de saisie local");
            var champs=new Champs(fen);
            var texte=new Brouillon{Jeu="Démo GPU.exe",Description="Écran noir",Etapes="Résumé GPU",Modele=Modele.Delai};
            champs.Remplir(texte);
            verifier(champs.Lire("jeu")=="Other Application" && champs.Lire("textBoxAffectedApps")==texte.Jeu,
                     "nom manuel dans le champ dédié et non dans la recherche");
            bool interditNom=false;
            try{champs.RenseignerNom("overwrite.exe");}catch(InvalidOperationException){interditNom=true;}
            verifier(interditNom && champs.Lire("textBoxAffectedApps")==texte.Jeu,"préserver un nom manuel déjà saisi");
            verifier(frappes==texte.Jeu.Length && relachements==frappes,"événements de saisie du sélecteur d’application");
            verifier(touchesDescription==texte.Description.Length && touchesEtapes==texte.Etapes.Length,"validation clavier du résumé et des étapes");
            verifier(champs.BilanFinal(Retour.Inconnu,texte)==Retour.BrouillonOuvert,"formulaire intact sans confirmation");
            verifier(champs.BilanFinal(Retour.NonEnvoye,texte)==Retour.NonEnvoye,"non-envoi explicite prioritaire");
            verifier(champs.BilanFinal(Retour.Traitement,texte)==Retour.Traitement,"traitement sans confirmation");
            verifier(champs.BilanFinal(Retour.Inconnu,new Brouillon{Jeu="Different.exe"})==Retour.Inconnu,"brouillon modifié non attribué");
            verifier(validations==3,"validation des menus AMD, même si le pilote est présélectionné");
            verifier(choixActifs==3,"validation native pendant que chaque liste a le focus");
            verifier(champs.Lire("customComboBoxPowerSupplyWattage")=="Non disponible","ne jamais inventer une puissance");
            bool protege=false;
            try{champs.Remplir(texte);}catch(InvalidOperationException){protege=true;}
            verifier(protege && envois==0,"ne pas écraser le brouillon ni cliquer");
            bool interdit=false;
            try{champs.ValiderBouton(testBouton);}catch(InvalidOperationException){interdit=true;}
            verifier(interdit && envois==0,"bouton sans focus non activé");
            System.Windows.Automation.AutomationElement.FromHandle(testBouton).SetFocus();
            champs.ValiderBouton(testBouton);
            verifier(envois==1,"appui ciblé unique sur le bouton de la maquette");
        }finally{
            if(formulaire!=null && formulaire.IsHandleCreated)formulaire.BeginInvoke((Action)formulaire.Close);
            thread.Join(3000);
        }
        verifier(edites,"champs modifiés comme une saisie utilisateur");
    }
    static void Cas(string message,Retour attendu,Action<bool,string> verifier)
    {
        using var pret=new ManualResetEventSlim();
        using var p=Process.GetCurrentProcess();
        int n=0,reservations=0;
        IntPtr principale=IntPtr.Zero,bouton=IntPtr.Zero;
        Form formulaire=null,dialogue=null;
        Exception probleme=null;
        var thread=new Thread(()=>{
            try{
                using var f=new Fenetre("Banc local");
                formulaire=f;
                var b=new Button{Name="boutonTest",Text="Essai",Dock=DockStyle.Bottom};
                f.Controls.Add(b);
                var saisie=new TextBox{Text="Votre rapport a été envoyé à AMD."};
                f.Controls.Add(saisie);
                if(message=="ancien")f.Controls.Add(new Label{Text="Votre rapport a été envoyé à AMD.",Dock=DockStyle.Top});
                b.Click+=(s,e)=>{
                    Interlocked.Increment(ref n);
                    if(message=="fermer"){f.Close();return;}
                    if(message=="")return;
                    using var d=new Fenetre(message=="SendingReportForm"?message:"Résultat du banc");
                    d.Controls.Add(new Label{Name="m_lblCDContentText",Text=message,Dock=DockStyle.Fill});
                    dialogue=d;
                    d.ShowDialog(f);
                };
                f.Shown+=(s,e)=>{principale=f.Handle;bouton=b.Handle;pret.Set();};
                Application.Run(f);
            } catch(Exception e){probleme=e;pret.Set();}
        }){IsBackground=true};
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        try{
            if(!pret.Wait(4000)||probleme!=null)throw new Exception("Échec du banc local.");
            bool bloque=false;
            Retour r=Retour.Inconnu;
            try {
                r=Accuse.Suivre(p,principale,()=>{
                    reservations++;
                    if(message=="réservation")throw new DejaReserve();
                },()=>{
                    if(Volatile.Read(ref reservations)!=1)throw new Exception("Action sans réservation.");
                    Accuse.Bouton(p.Id,bouton,"boutonTest","Essai").Invoke();
                },TimeSpan.FromMilliseconds(message==""||message=="fermer"?850:2600));
            }catch(DejaReserve){bloque=message=="réservation";}
            catch(InvalidOperationException) when(message=="ancien"){bloque=true;}
            if(message=="réservation"||message=="ancien")
                verifier(bloque && n==0 && reservations==(message=="ancien"?0:1),"aucun clic si "+message);
            else {
                verifier(r==attendu,"retour de la maquette attendu "+attendu+", obtenu "+r+" (actions "+n+")");
                verifier(n==1 && reservations==1,"action unique sur la maquette");
            }
        }finally{
            try{if(dialogue!=null && !dialogue.IsDisposed)dialogue.BeginInvoke((Action)dialogue.Close);}catch{}
            try{if(formulaire!=null && !formulaire.IsDisposed)formulaire.BeginInvoke((Action)formulaire.Close);}catch{}
            thread.Join(3000);
        }
    }
}
