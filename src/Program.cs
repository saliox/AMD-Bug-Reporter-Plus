// AMD Bug Reporter+ | Diffusion gratuite, revente interdite. Voir LICENSE.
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
using static AmdBugReporter.Langue;

[assembly: AssemblyTitle("AMD Bug Reporter+")]
#if COMPAT_150
// The original updater checks both strings before applying a signed update.
[assembly: AssemblyProduct("Sentinelle")]
#else
[assembly: AssemblyProduct("AMD Bug Reporter+")]
#endif
[assembly: AssemblyMetadata("Licence","Licence AMD Bug Reporter+ de diffusion gratuite 1.0")]
[assembly: AssemblyDescription("Surveillance des incidents AMD et signalement des incidents graphiques Radeon")]
[assembly: AssemblyVersion("1.5.3.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

namespace AmdBugReporter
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
        [STAThread] static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if(args.Length==1 && args[0]=="--controle-version")return Installation.Controle();
            if(args.Length>0 && args[0]=="--appliquer"){
                int resultat=Installation.Appliquer(args);
                if(resultat>=3 && args[3]=="restart")
                    MessageBox.Show(T("updateFail"),Langue.Produit,MessageBoxButtons.OK,MessageBoxIcon.Warning);
                return resultat;
            }
            using var unique=new Mutex(true,@"Local\SentinelleRadeon.Mono.1",out var premier);
            using var reveil=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\SentinelleRadeon.Vue.1");
            bool fond=args.Contains("--fond");
            if(!premier){if(!fond)reveil.Set();return 0;}
            try{
                var stockage=new Stockage();
                var etat=stockage.ChargerOuCreer(DateTime.UtcNow);
                Langue.Choisir(etat.LangueInterface);
                if(etat.Recuperation)MessageBox.Show(T("recovery"),Langue.Produit,MessageBoxButtons.OK,MessageBoxIcon.Warning);
                using var contexte=new Controleur(stockage,etat,reveil,fond);
                Application.Run(contexte);
            } catch(Exception) {
                MessageBox.Show(T("startFail"),Langue.Produit,MessageBoxButtons.OK,MessageBoxIcon.Warning);
                return 1;
            }
            return 0;
        }
    }

    internal sealed class Controleur:ApplicationContext
    {
        readonly Stockage disque;
        readonly Actualiseur mises;
        bool quitterApres, redemarrer, nettoye;
        readonly Registre etat;
        readonly EventWaitHandle reveil;
        readonly Contexte contexte=new();
        readonly Tableau vue;
        readonly NotifyIcon icone;
        readonly ToolStripMenuItem mode,barre,pause,fondActif,iconeSeule,demarrage;
        int generationSuivi;
#if TESTS
        internal ContextMenuStrip MenuTest=>icone.ContextMenuStrip;
        internal bool Termine=>arret;
#endif
        readonly System.Windows.Forms.Timer horloge=new(){Interval=1200};
        Machine machine;
        DateTime controle, lecture, sauvegarde, prochain, materiel;
        readonly System.Collections.Generic.Dictionary<string,DateTime> manques=new();
        bool occupe, arret, panne, initial=true;
        string alerte="";
        public Controleur(Stockage stockage,Registre registre,EventWaitHandle signal,bool fond)
        {
            disque=stockage; etat=registre; reveil=signal;
            mises=new Actualiseur(etat,()=>{try{Sauver();return true;}catch{Actualiser();return false;}});
            mises.Changement+=()=>{if(mises.Prete!=null)Notifier(mises.Message);};
            vue=new Tableau();
            vue.AppliquerBarre(etat.BarreDesTaches);
            var handle=vue.Handle;
            vue.ChangerMode+=Basculer;
            vue.ChangerDemarrage+=ChangerDemarrage;
            vue.ChangerBarre+=ChangerBarre;
            vue.ChangerLangue+=ChangerLangue;
            vue.Nouveautes+=Nouveautes;
            vue.Quitter+=Fermer;
            vue.Ouvrir+=Ouvrir;
            vue.FormClosing+=(s,e)=>{
                if(e.CloseReason!=CloseReason.UserClosing||arret)return;
                e.Cancel=true;
                if(!vue.FermerFenetre(etat))vue.BeginInvoke((Action)Fermer);
            };
            var menu=new ContextMenuStrip();
            ToolStripMenuItem Option(string cle,Action action){
                var item=new ToolStripMenuItem(T(cle),null,(s,e)=>action()){Tag=cle,Name=cle};
                menu.Items.Add(item);
                return item;
            }
            Option("show",Afficher);
            pause=Option("pauseMonitor",Suspendre);
            menu.Items.Add(new ToolStripSeparator());
            mode=Option("auto",()=>Basculer(!etat.Automatique));
            demarrage=Option("startup",()=>ChangerDemarrage(!Demarrage.Actif));
            barre=Option("taskbar",()=>ChangerBarre(!etat.BarreDesTaches));
            fondActif=Option("background",()=>ReglerFermeture(true));
            iconeSeule=Option("trayOnly",()=>ReglerFermeture(false));
            menu.Items.Add(new ToolStripSeparator());
            Option("bug",()=>{Afficher();Panneau.Ouvrir(vue,Rubrique.Signaler);});
            Option("news",()=>{Afficher();Nouveautes();});
            Option("license",AfficherLicence);
            menu.Items.Add(new ToolStripSeparator());
            Option("quit",Fermer);
            icone=new NotifyIcon{Icon=vue.Icon,Text=Langue.Produit,ContextMenuStrip=menu};
            icone.MouseClick+=(s,e)=>{
                if(e.Button==MouseButtons.Left && !arret)
                    menu.Show(Cursor.Position,ToolStripDropDownDirection.AboveLeft);
            };
            vue.Actions.Click+=(s,e)=>menu.Show(vue.Actions,new Point(vue.Actions.Width,vue.Actions.Height),ToolStripDropDownDirection.BelowLeft);
            icone.BalloonTipClicked+=(s,e)=>Afficher();
            Actualiser();
#if !TESTS
            icone.Visible=true;
            if(!fond)Afficher();
            else if(etat.BarreDesTaches){vue.WindowState=FormWindowState.Minimized;vue.Show();}
            horloge.Tick+=Battement;
            horloge.Start();
#endif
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
        void Nouveautes()
        {
            using var vueMaj=new Panneau(Rubrique.Nouveautes,mises:mises){Icon=vue.Icon};
            if(vueMaj.ShowDialog(vue)==DialogResult.Retry && mises.Prete!=null){
                redemarrer=true;
                Fermer();
            }
        }
        static void AfficherLicence()
        {
            using var flux=typeof(Program).Assembly.GetManifestResourceStream("AmdBugReporter.Licence");
            if(flux==null)return;
            using var lecteur=new StreamReader(flux);
            using var fenetre=new Form {
                Text=Langue.Produit+" • "+T("license")+" (FR)",
                StartPosition=FormStartPosition.CenterScreen,AutoScaleMode=AutoScaleMode.Dpi,
                ClientSize=new Size(680,520),MinimumSize=new Size(370,300),Padding=new Padding(16),
                BackColor=Color.White,Font=SystemFonts.MessageBoxFont
            };
            var texte=new TextBox {
                Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,BackColor=Color.White,
                BorderStyle=BorderStyle.None,Dock=DockStyle.Fill,AccessibleName=T("license"),
                Text=lecteur.ReadToEnd().Replace("\r\n","\n").Replace("\n","\r\n")
            };
            fenetre.Controls.Add(texte);
            fenetre.Shown+=(s,e)=>texte.Select(0,0);
            fenetre.ShowDialog();
        }
        void Notifier(string msg,ToolTipIcon type=ToolTipIcon.Info)
        {
            if(!arret)icone.ShowBalloonTip(7000,Langue.Produit,msg,type);
        }
        void Actualiser()
        {
            if(arret)return;
            mode.Checked=etat.Automatique;
            barre.Checked=etat.BarreDesTaches;
            fondActif.Checked=etat.ResterActif;
            iconeSeule.Enabled=etat.ResterActif && etat.BarreDesTaches;
            iconeSeule.Checked=etat.ResterActif && (etat.IconeSeule || !etat.BarreDesTaches);
#if !TESTS
            demarrage.Checked=Demarrage.Actif;
#endif
            pause.Tag=etat.SuiviSuspendu?"resumeMonitor":"pauseMonitor";
            foreach(var item in icone.ContextMenuStrip.Items.OfType<ToolStripMenuItem>())item.Text=T((string)item.Tag);
            icone.Text=Langue.Produit+" • "+T(etat.SuiviSuspendu?"paused":alerte!=""?"review":etat.Automatique?"enabled":"local");
            vue.Actualiser(etat,machine,lecture,alerte,demarrage.Checked);
        }
        void ReglerFermeture(bool garder)
        {
            bool actif=etat.ResterActif,seule=etat.IconeSeule;
            if(garder)etat.ResterActif=!actif;else etat.IconeSeule=!seule;
            try{Sauver();}catch{etat.ResterActif=actif;etat.IconeSeule=seule;}
            Actualiser();
        }
        void Suspendre()
        {
            generationSuivi++;
            etat.Suspendre(!etat.SuiviSuspendu,DateTime.UtcNow);
            contexte.Oublier();
            controle=etat.DerniereLecture;
            manques.Clear();
            prochain=default;
            try{Sauver();alerte="";}catch{}
            Actualiser();
        }
        void Sauver()
        {
            try {disque.Sauver(etat);sauvegarde=DateTime.UtcNow;panne=false;}
            catch{
                panne=true;
                etat.Basculer(false,DateTime.UtcNow);
                alerte="saveFail";
                Notifier(T(alerte),ToolTipIcon.Warning);
                throw;
            }
        }
        void Basculer(bool actif)
        {
            if(actif && !etat.Automatique)
            {
                Afficher();
                var accord=Panneau.Ouvrir(vue,Rubrique.Consentement);
                if(accord!=DialogResult.Yes){Actualiser();return;}
            }
            etat.Basculer(actif,DateTime.UtcNow);
            if(!actif)contexte.Oublier();
            try{Sauver();alerte="";}catch{}
            Actualiser();
        }
        void ChangerLangue(string choix)
        {
            string avant=etat.LangueInterface;
            etat.LangueInterface=choix;
            try{Sauver();Langue.Choisir(choix);}
            catch{etat.LangueInterface=avant;}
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
                if(!panne)alerte="settingsFail";
            }
            Actualiser();
        }
        void ChangerDemarrage(bool actif)
        {
            try {Demarrage.Actif=actif;}
            catch{MessageBox.Show(vue,T("settingsFail"),Langue.Produit);}
            Actualiser();
        }
        async void Ouvrir(Rapport selection)
        {
            if(occupe){Notifier(T("operationBusy"));return;}
            occupe=true;
            try{
                if(selection==null){
                    using var outil=await Task.Run(()=>OutilAmd.Ouvrir());
                    return;
                }
                if(!etat.Rapports.Contains(selection) || !selection.PeutPreRemplir)return;
                if(disque.DejaTente(selection) || vue.Reperes.Groupe(selection) && vue.Reperes.Etat(selection)!=Statut.AVerifier){
                    MessageBox.Show(vue,T("duplicate"),Langue.Produit);return;
                }
                var b=selection.Composer();
                var appareil=await Task.Run(Machine.Lire);
                if(arret || quitterApres)return;
                b.PiloteAConfirmer=!selection.PiloteVerifie(appareil);
                using var p=await Task.Run(()=>Transmission.Preparer(b,DateTime.UtcNow,true));
                if(!arret && b.PiloteAConfirmer)Notifier(T("formCheck"));
            }
            catch(Exception){if(!arret)MessageBox.Show(vue,T(selection==null?"unavailable":"prefillFail"),"AMD Bug Report Tool");}
            finally{occupe=false;if(quitterApres)Fermer();}
        }
        async void Battement(object sender,EventArgs args)
        {
            if(arret)return;
            if(!nettoye){nettoye=true;_ = Task.Run(Installation.Nettoyer);}
            if(quitterApres){if(!occupe)Fermer();return;}
            if(!panne && !occupe && mises.Echeance(DateTime.UtcNow) && NetworkInterface.GetIsNetworkAvailable())
                _ = mises.Verifier();
            if(reveil.WaitOne(0))Afficher();
            if(etat.SuiviSuspendu)return;
            if(etat.Automatique)contexte.Observer();
            if(occupe || DateTime.UtcNow<prochain)return;
            occupe=true;
            try{
                var instant=DateTime.UtcNow;
                int cycle=generationSuivi;
                var depuis=controle==default?(etat.DerniereLecture==default?instant.AddDays(-30):etat.DerniereLecture.AddMinutes(-2)):controle.AddSeconds(-25);
                if(depuis>instant || depuis<instant.AddDays(-30))depuis=instant.AddDays(-30);
                if(depuis<etat.RepriseSuivi)depuis=etat.RepriseSuivi;
                if(machine==null || instant>materiel.AddMinutes(10))
                {
                    machine=await Task.Run(Machine.Lire);
                    if(arret||cycle!=generationSuivi)return;
                    materiel=instant;
                }
                var partiel=new System.Collections.Generic.HashSet<string>();
                var limites=manques.ToDictionary(p=>p.Key,p=>p.Value);
                DateTime Reprendre(string canal)=>limites.TryGetValue(canal,out var date)
                    && date>=etat.RepriseSuivi && date>=instant.AddDays(-30) && date<depuis?date:depuis;
                var traces=await Task.Run(()=>Detection.Collecter(depuis,machine,s=>partiel.Add(s),Reprendre));
                if(arret||cycle!=generationSuivi)return;
                if(etat.Automatique)foreach(var t in traces.Where(t=>t.Quand>=etat.Debut))contexte.Completer(t);
                var changements=etat.Integrer(traces,machine,DateTime.UtcNow);
                if(initial || changements>0 || vue.Reperes.DateLecture<instant.AddMinutes(-10)) {
                    var reperes=await Task.Run(()=>ReperesLocaux.Lire(instant));
                    if(arret||cycle!=generationSuivi)return;
                    vue.Reperes=reperes;
                }
                // Preserve missed intervals without rescanning healthy channels.
                manques.Clear();
                foreach(var canal in partiel)manques[canal]=Reprendre(canal);
                lecture=controle=instant;
                etat.DerniereLecture=manques.Count==0?instant:manques.Values.Min();
                if(changements>0 || initial || panne || instant>sauvegarde.AddMinutes(15))Sauver();
                initial=false;
                alerte=partiel.Count!=0?"partial":machine.Radeon?"":"noRadeon";
                Actualiser();
                var r=etat.Suivant(DateTime.UtcNow);
                if(!partiel.Contains("Application") && !partiel.Contains("System") && r!=null && !quitterApres && machine.Radeon && !panne && Transmission.SessionDisponible())
                {
                    if(DateTime.UtcNow-r.Quand>TimeSpan.FromHours(48))
                        etat.Reporter(r,DateTime.UtcNow,"Incident ancien.",false);
                    else if(!NetworkInterface.GetIsNetworkAvailable())
                    {
                        r.ProchainEssai=DateTime.UtcNow.AddMinutes(3);
                        r.CodeNote="network";r.Note="Réseau indisponible. Reprise automatique à la reconnexion.";
                    } else await Transmettre(r);
                    if(arret)return;
                    Sauver();Actualiser();
                }
            } catch(Exception) {
                if(arret)return;
                if(!panne)alerte="partial";
                Actualiser();
            } finally {prochain=DateTime.UtcNow.AddSeconds(12); occupe=false;if(quitterApres)Fermer();}
        }
        async Task Transmettre(Rapport r)
        {
            var b=r.Composer();
            r.CodeNote="prepare";r.Note="Vérification du pilote et remplissage du formulaire AMD.";
            Actualiser();
            try
            {
                if(disque.DejaTente(r))throw new DejaReserve();
                var appareil=await Task.Run(Machine.Lire);
                if(!r.PiloteVerifie(appareil))
                {
                    etat.Reporter(r,DateTime.UtcNow,"La carte ou le pilote a changé depuis l’incident.",false);return;
                }
                if(arret || etat.SuiviSuspendu || !etat.Automatique || r.Etat!=Statut.EnAttente)return;
                using var p=await Task.Run(()=>Transmission.Preparer(b,r.Quand));
                if(arret||etat.SuiviSuspendu||!etat.Automatique||r.Etat!=Statut.EnAttente)return;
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
                Accuse.Consigner(r,resultat);
#endif
            }
            catch(Exception e)
            {
                if(arret)return;
                if(e.GetBaseException() is DejaReserve doublon){
                    r.Etat=Statut.AVerifier;
                    r.CodeNote="duplicate";r.Note=doublon.Message;
                }else if(e.GetBaseException() is FormulaireOccupe attente && r.Etat==Statut.EnAttente && r.Tentative==default){
                    r.CodeNote="busy";r.Note=attente.Message;
                    r.ProchainEssai=DateTime.UtcNow.AddMinutes(1);
                }else if(r.Tentative!=default){
                    r.Etat=Statut.AVerifier;
                    r.CodeNote="noRetry";r.Note="Envoi incertain. Aucun renvoi automatique pour éviter un doublon.";
                } else {
                    string raison=e.GetBaseException() is InvalidOperationException ex?ex.Message:"Formulaire AMD indisponible.";
                    etat.Reporter(r,DateTime.UtcNow,raison,true);
                }
            }
            if(r.Etat!=Statut.EnAttente && r.Etat!=Statut.Local)
                Notifier(Langue.Titre(r)+". "+Langue.Bilan(r),r.Etat==Statut.Confirme?ToolTipIcon.Info:ToolTipIcon.Warning);
        }
        void Fermer()
        {
            if(arret)return;
            if(mises.Prete!=null && (mises.Auto || redemarrer)){
                if(occupe){
                    if(!quitterApres)Notifier(T("updateWait"));
                    quitterApres=true;
                    return;
                }
                quitterApres=false;
                try{Sauver();Installation.Preparer(mises.Prete,redemarrer);}
                catch{
                    MessageBox.Show(vue,T("updateFail"),Langue.Produit,MessageBoxButtons.OK,MessageBoxIcon.Warning);
                    if(redemarrer){redemarrer=false;return;}
                }
            }
            arret=true;horloge.Stop();
            mises.Dispose();
            try{disque.Sauver(etat);}catch{}
            icone.Visible=false;
            ExitThread();
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing)
            {
                arret=true;
                mises.Dispose();
                horloge.Dispose();
                icone.Visible=false;
                icone.ContextMenuStrip?.Dispose();
                icone.Dispose();vue.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
