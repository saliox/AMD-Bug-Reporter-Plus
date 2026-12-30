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
        Cas("Votre rapport a été envoyé à AMD.",Retour.Reussi,verifier);
        Cas("Votre rapport n’a pas encore été envoyé à AMD.",Retour.NonEnvoye,verifier);
        Cas("Veuillez corriger les champs requis.",Retour.Saisie,verifier);
        Cas("Failed to submit your report.",Retour.Refuse,verifier);
        Cas("Merci pour votre temps.",Retour.Dialogue,verifier);
        Cas("",Retour.Inconnu,verifier);
        Cas("fermer",Retour.Ferme,verifier);
        Cas("réservation",Retour.Inconnu,verifier);
        Cas("ancien",Retour.Inconnu,verifier);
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
                    using var d=new Fenetre("Résultat du banc");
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
