// Sentinelle | Diffusion gratuite, revente interdite. Voir LICENSE.
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Sentinelle")]
[assembly: AssemblyProduct("Sentinelle")]
[assembly: AssemblyMetadata("Licence","Licence Sentinelle de diffusion gratuite 1.0")]
[assembly: AssemblyDescription("Surveillance des incidents AMD et signalement des incidents graphiques Radeon")]
[assembly: AssemblyVersion("1.3.0.0")]

namespace Sentinelle
{
    internal static class Demarrage
    {
        const string Cle=@"Software\Microsoft\Windows\CurrentVersion\Run", Nom="SentinelleRadeon";
        static string Commande=>"\""+Application.ExecutablePath+"\" --fond";
        public static bool ActifPour(string exe)
        {
            using var k=Registry.CurrentUser.OpenSubKey(Cle);
            return string.Equals(k?.GetValue(Nom) as string,"\""+exe+"\" --fond",StringComparison.OrdinalIgnoreCase);
        }
        public static bool Actif
        {
            get => ActifPour(Application.ExecutablePath);
            set
            {
                using var k=Registry.CurrentUser.CreateSubKey(Cle);
                if(value)k.SetValue(Nom,Commande,RegistryValueKind.String);
                else if(Actif)k.DeleteValue(Nom,false);
            }
        }
    }

    internal static class Program
    {
        [STAThread] static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using var unique=new Mutex(true,@"Local\SentinelleRadeon.Mono.1",out var premier);
            using var reveil=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\SentinelleRadeon.Vue.1");
            bool fond=args.Contains("--fond");
            if(!premier){if(!fond)reveil.Set();return;}
            try{
                var stockage=new Stockage();
                var etat=stockage.ChargerOuCreer(DateTime.UtcNow);
                using var contexte=new Controleur(stockage,etat,reveil,fond);
                Application.Run(contexte);
            } catch(Exception e) {
                MessageBox.Show("Démarrage interrompu. Aucun nouvel envoi."+Environment.NewLine+e.Message,"Sentinelle",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            }
        }
    }

    internal sealed class Controleur:ApplicationContext
    {
        readonly Stockage disque;
        readonly Registre etat;
        readonly EventWaitHandle reveil;
        readonly Contexte contexte=new();
        readonly Tableau vue;
        readonly NotifyIcon icone;
        readonly ToolStripMenuItem mode,barre;
        readonly System.Windows.Forms.Timer horloge=new(){Interval=1200};
        Machine machine;
        DateTime controle, lecture, sauvegarde, prochain, materiel;
        bool occupe, arret, panne, initial=true;
        string alerte="";
        public Controleur(Stockage stockage,Registre registre,EventWaitHandle signal,bool fond)
        {
            disque=stockage; etat=registre; reveil=signal;
            vue=new Tableau();
            vue.AppliquerBarre(etat.BarreDesTaches);
            var handle=vue.Handle;
            vue.ChangerMode+=Basculer;
            vue.ChangerDemarrage+=ChangerDemarrage;
            vue.ChangerBarre+=ChangerBarre;
            vue.Quitter+=Fermer;
            vue.Ouvrir+=Ouvrir;
            vue.FormClosing+=(s,e)=>{if(e.CloseReason==CloseReason.UserClosing&&!arret){e.Cancel=true;vue.Reduire();}};
            var menu=new ContextMenuStrip();
            menu.Items.Add("Ouvrir Sentinelle",null,(s,e)=>Afficher());
            mode=new ToolStripMenuItem("Envoi automatique à AMD",null,(s,e)=>Basculer(!etat.Automatique));
            menu.Items.Add(mode);
            barre=new ToolStripMenuItem("Afficher dans la barre des tâches",null,(s,e)=>ChangerBarre(!etat.BarreDesTaches));
            menu.Items.Add(barre);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Licence de Sentinelle",null,(s,e)=>AfficherLicence());
            menu.Items.Add("Quitter",null,(s,e)=>Fermer());
            icone=new NotifyIcon{Icon=vue.Icon,Text="Sentinelle",ContextMenuStrip=menu,Visible=true};
            icone.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left)Afficher();};
            icone.BalloonTipClicked+=(s,e)=>Afficher();
            Actualiser();
            if(!fond)Afficher();
            else if(etat.BarreDesTaches){vue.WindowState=FormWindowState.Minimized;vue.Show();}
            horloge.Tick+=Battement;
            horloge.Start();
        }
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h,int commande);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        void Afficher()
        {
            if(!vue.Visible)vue.Show();
            if(vue.WindowState==FormWindowState.Minimized)vue.WindowState=FormWindowState.Normal;
            if(!IsWindowVisible(vue.Handle))ShowWindow(vue.Handle,9);
            vue.BringToFront();
            vue.Activate();
        }
        static void AfficherLicence()
        {
            using var flux=typeof(Program).Assembly.GetManifestResourceStream("Sentinelle.Licence");
            if(flux==null)return;
            using var lecteur=new StreamReader(flux);
            using var fenetre=new Form {
                Text="Sentinelle • Licence de diffusion gratuite",
                StartPosition=FormStartPosition.CenterScreen,AutoScaleMode=AutoScaleMode.Dpi,
                ClientSize=new Size(680,520),MinimumSize=new Size(370,300),Padding=new Padding(16),
                BackColor=Color.White,Font=SystemFonts.MessageBoxFont
            };
            var texte=new TextBox {
                Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,BackColor=Color.White,
                BorderStyle=BorderStyle.None,Dock=DockStyle.Fill,AccessibleName="Texte de la licence",
                Text=lecteur.ReadToEnd().Replace("\r\n","\n").Replace("\n","\r\n")
            };
            fenetre.Controls.Add(texte);
            fenetre.Shown+=(s,e)=>texte.Select(0,0);
            fenetre.ShowDialog();
        }
        void Notifier(string msg,ToolTipIcon type=ToolTipIcon.Info)
        {
            if(!arret)icone.ShowBalloonTip(7000,"Sentinelle",msg,type);
        }
        void Actualiser()
        {
            if(arret)return;
            mode.Checked=etat.Automatique;
            barre.Checked=etat.BarreDesTaches;
            icone.Text="Sentinelle • "+(alerte!=""?"À vérifier":etat.Automatique?"Envoi automatique":"Suivi local");
            vue.Actualiser(etat,machine,lecture,alerte,Demarrage.Actif);
        }
        void Sauver()
        {
            try {disque.Sauver(etat);sauvegarde=DateTime.UtcNow;panne=false;}
            catch{
                panne=true;
                etat.Basculer(false,DateTime.UtcNow);
                alerte="Envoi suspendu. Impossible d’enregistrer le suivi local.";
                Notifier(alerte,ToolTipIcon.Warning);
                throw;
            }
        }
        void Basculer(bool actif)
        {
            if(actif && !etat.Automatique)
            {
                Afficher();
                var accord=MessageBox.Show(vue,
                    "Pour chaque nouvel incident admissible, Sentinelle remplira le formulaire officiel et demandera l’envoi à AMD sans autre confirmation.\n\n"+
                    "Le rapport peut indiquer l’heure, l’application ou le jeu, le module et le code d’erreur. L’outil AMD joint des informations sur le matériel, Windows et les pilotes.\n\n"+
                    "Tu peux désactiver les prochains envois à tout moment. Activer l’envoi automatique ?",
                    "Envoi de rapports à AMD",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2);
                if(accord!=DialogResult.Yes){Actualiser();return;}
            }
            etat.Basculer(actif,DateTime.UtcNow);
            if(!actif)contexte.Oublier();
            try{Sauver();alerte="";}catch{}
            Actualiser();
        }
        void ChangerBarre(bool visible)
        {
            bool ancienne=etat.BarreDesTaches;
            etat.BarreDesTaches=visible;
            try{
                Sauver();
                vue.AppliquerBarre(visible);
                if(visible && !vue.Visible){vue.WindowState=FormWindowState.Minimized;vue.Show();}
            }catch{
                etat.BarreDesTaches=ancienne;
                vue.AppliquerBarre(ancienne);
                if(!panne)alerte="Impossible de modifier la barre des tâches.";
            }
            Actualiser();
        }
        void ChangerDemarrage(bool actif)
        {
            try {Demarrage.Actif=actif;}
            catch{MessageBox.Show(vue,"Windows n’a pas pu modifier le lancement à l’ouverture de session.","Sentinelle");}
            Actualiser();
        }
        async void Ouvrir()
        {
            if(occupe)return;
            occupe=true;
            try{using var p=await Task.Run(()=>OutilAmd.Ouvrir());}
            catch(Exception e){if(!arret)MessageBox.Show(vue,e.Message,"AMD Bug Report Tool");}
            finally{occupe=false;}
        }
        async void Battement(object sender,EventArgs args)
        {
            if(arret)return;
            if(reveil.WaitOne(0))Afficher();
            if(etat.Automatique)contexte.Observer();
            if(occupe || DateTime.UtcNow<prochain)return;
            occupe=true;
            try{
                var instant=DateTime.UtcNow;
                var depuis=controle==default?(etat.DerniereLecture==default?instant.AddDays(-30):etat.DerniereLecture.AddMinutes(-2)):controle.AddSeconds(-25);
                if(depuis>instant || depuis<instant.AddDays(-30))depuis=instant.AddDays(-30);
                if(machine==null || instant>materiel.AddMinutes(10))
                {
                    machine=await Task.Run(Machine.Lire);
                    materiel=instant;
                }
                var partiel=new System.Collections.Generic.HashSet<string>();
                var traces=await Task.Run(()=>Detection.Collecter(depuis,machine,s=>partiel.Add(s)));
                if(arret)return;
                if(etat.Automatique)foreach(var t in traces.Where(t=>t.Quand>=etat.Debut))contexte.Completer(t);
                var changements=etat.Integrer(traces,machine,DateTime.UtcNow);
                if(initial || changements>0 || vue.Reperes.DateLecture<instant.AddMinutes(-10)) {
                    var reperes=await Task.Run(()=>ReperesLocaux.Lire(instant));
                    if(arret)return;
                    vue.Reperes=reperes;
                }
                lecture=controle=etat.DerniereLecture=instant;
                if(changements>0 || initial || panne || instant>sauvegarde.AddMinutes(15))Sauver();
                initial=false;
                alerte=partiel.Count!=0?"Lecture partielle • "+string.Join(", ",partiel):
                    machine.Radeon?"":"Suivi local. Envoi Radeon indisponible.";
                Actualiser();
                var r=etat.Suivant(DateTime.UtcNow);
                if(r!=null && machine.Radeon && !panne && Transmission.SessionDisponible())
                {
                    if(DateTime.UtcNow-r.Quand>TimeSpan.FromHours(48))
                        etat.Reporter(r,DateTime.UtcNow,"Incident ancien.",false);
                    else if(!NetworkInterface.GetIsNetworkAvailable())
                    {
                        r.ProchainEssai=DateTime.UtcNow.AddMinutes(3);
                        r.Note="Réseau indisponible. Reprise automatique à la reconnexion.";
                    } else await Transmettre(r);
                    if(arret)return;
                    Sauver();Actualiser();
                }
            } catch(Exception e) {
                if(arret)return;
                if(!panne)alerte="Lecture temporairement indisponible ("+e.GetBaseException().GetType().Name+").";
                Actualiser();
            } finally {prochain=DateTime.UtcNow.AddSeconds(12); occupe=false;}
        }
        async Task Transmettre(Rapport r)
        {
            var b=r.Composer();
            r.Note="Vérification du pilote et remplissage du formulaire AMD.";
            Actualiser();
            try
            {
                if(disque.DejaTente(r))throw new DejaReserve();
                var appareil=await Task.Run(Machine.Lire);
                if(!appareil.Radeon || r.Carte!=appareil.Carte || r.Pilote!=appareil.Pilote)
                {
                    etat.Reporter(r,DateTime.UtcNow,"La carte ou le pilote a changé depuis l’incident.",false);return;
                }
                if(arret || !etat.Automatique || r.Etat!=Statut.EnAttente)return;
                using var p=await Task.Run(()=>Transmission.Preparer(b,r.Quand));
                if(arret||!etat.Automatique||r.Etat!=Statut.EnAttente)return;
#if !TESTS
                var resultat=await Task.Run(()=>Transmission.Envoyer(p,b,()=>{
                    // Le marqueur durable précède le clic, même si Windows s'arrête pendant l'upload.
                    vue.Invoke((Action)(()=>{
                        if(arret || panne || !Transmission.SessionDisponible())throw new InvalidOperationException("Session indisponible.");
                        etat.Marquer(r,DateTime.UtcNow);
                        disque.Reserver(r);
                        Sauver();Actualiser();
                    }));
                },()=>(bool)vue.Invoke((Func<bool>)(()=>!arret && !panne && etat.PeutConfier(r)))));
                if(arret)return;
                r.Etat=Accuse.Etat(resultat);
                r.Note=Accuse.Note(resultat);
#endif
            }
            catch(Exception e)
            {
                if(arret)return;
                if(e.GetBaseException() is DejaReserve doublon){
                    r.Etat=Statut.AVerifier;
                    r.Note=doublon.Message;
                }else if(e.GetBaseException() is FormulaireOccupe attente && r.Etat==Statut.EnAttente && r.Tentative==default){
                    r.Note=attente.Message;
                    r.ProchainEssai=DateTime.UtcNow.AddMinutes(1);
                }else if(r.Tentative!=default){
                    r.Etat=Statut.AVerifier;
                    r.Note="Envoi incertain. Aucun renvoi automatique pour éviter un doublon.";
                } else {
                    string raison=e.GetBaseException() is InvalidOperationException ex?ex.Message:"Formulaire AMD indisponible.";
                    etat.Reporter(r,DateTime.UtcNow,raison,true);
                }
            }
            if(r.Etat!=Statut.EnAttente && r.Etat!=Statut.Local)
                Notifier(r.Raison+". "+r.Note,r.Etat==Statut.Confirme?ToolTipIcon.Info:ToolTipIcon.Warning);
        }
        void Fermer()
        {
            if(arret)return;
            arret=true;horloge.Stop();
            try{disque.Sauver(etat);}catch{}
            icone.Visible=false;
            ExitThread();
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing)
            {
                arret=true;
                horloge.Dispose();
                icone.Visible=false;
                icone.ContextMenuStrip?.Dispose();
                icone.Dispose();vue.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
