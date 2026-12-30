// AMD Bug Reporter+ | Diffusion gratuite, revente interdite. Voir LICENSE.
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using AmdBugReporter;

// Le rendu utilise le vrai tableau et uniquement des événements fictifs.
// Aucun appel au registre du PC, aux journaux, au bureau ou à un outil AMD.
internal static class Interface
{
    internal static void Executer(bool captures,Action<bool,string> verifier)
    {
        Exception erreur=null;
        var thread=new Thread(()=>{
            try{
                var date=new DateTime(2024,5,15,16,30,0,DateTimeKind.Local).ToUniversalTime();
                Langue.Choisir("en");
                var machine=new Machine{Carte="AMD Radeon",Pilote="demo",Radeon=true,UniquementAmd=true,ProcesseurAmd=true};
                var registre=Registre.Neuf(date.AddDays(-2),false);
                void Incident(int minutes,string type,string numero,string donnees=""){
                    var e=new Evenement{Date=date.AddMinutes(-minutes),Journal="Application",Numero=1001,Fournisseur="Windows Error Reporting"};
                    e.Champs["EventName"]=type;
                    e.Champs["P1"]=numero;
                    e.Champs["ReportId"]=Guid.NewGuid().ToString();
                    if(type=="APPCRASH"){e.Champs["P4"]="amdvlk64.dll";e.Champs["P7"]="c0000005";}
                    if(type=="MSI"){e.Fournisseur="MsiInstaller";e.Numero=11708;e.Donnees=donnees;}
                    var t=Detection.Identifier(e,machine)??throw new Exception("Événement de démonstration absent");
                    registre.Integrer(new[]{t},machine,date);
                }
                Incident(5,"LiveKernelEvent","141");
                Incident(38,"APPCRASH","Example.exe");
                Incident(92,"LiveKernelEvent","1A8");
                Incident(156,"MSI","","AMD Chipset Software");
                Incident(286,"LiveKernelEvent","117");
                using var vue=new Tableau{Opacity=0,StartPosition=FormStartPosition.Manual,Location=new Point(0,0)};
                void Actualiser()=>vue.Actualiser(registre,machine,date,"",false);
                vue.ChangerBarre+=valeur=>{registre.BarreDesTaches=valeur;vue.AppliquerBarre(valeur);Actualiser();};
                vue.ChangerLangue+=valeur=>{registre.LangueInterface=valeur;Langue.Choisir(valeur);Actualiser();};
                void Montrer(){vue.WindowState=FormWindowState.Normal;vue.Show();Application.DoEvents();Actualiser();Application.DoEvents();}
                Montrer();
                var controles=vue.Controls.OfType<Panel>().SelectMany(x=>x.Controls.OfType<Control>()).ToList();
                var barre=controles.OfType<CheckBox>().Single(x=>x.Name=="barre");
                var liste=controles.OfType<ListBox>().Single();
                var filtre=controles.OfType<ComboBox>().Single();
                verifier(liste.Items.Count==5 && barre.Checked && vue.ShowInTaskbar,"tableau initial");
                var prepare=controles.OfType<Button>().Single(x=>x.Name=="formulaire");
                Rapport demande=null;
                vue.Ouvrir+=r=>demande=r;
                prepare.PerformClick();
                verifier(prepare.Text==Langue.T("prefill") && demande==liste.SelectedItem && demande.Etat==Statut.Local &&
                    !registre.Automatique && demande.Tentative==default,"préremplissage sans envoi");
                verifier(controles.OfType<CheckBox>().Count(x=>x.Checked)==1,"envoi et lancement désactivés");
                void Capture(Form fenetre,string fichier){
                    if(!captures)return;
                    Directory.CreateDirectory("docs");
                    fenetre.Refresh();Application.DoEvents();
                    using var bitmap=new Bitmap(fenetre.Width,fenetre.Height);
                    fenetre.DrawToBitmap(bitmap,new Rectangle(Point.Empty,fenetre.Size));
                    var origine=fenetre.PointToScreen(Point.Empty);
                    var zone=new Rectangle(origine.X-fenetre.Left,origine.Y-fenetre.Top,fenetre.ClientSize.Width,fenetre.ClientSize.Height);
                    using var client=bitmap.Clone(zone,PixelFormat.Format24bppRgb);
                    client.Save(Path.Combine("docs",fichier+".png"),ImageFormat.Png);
                }
                Capture(vue,"tableau");
                if(captures){
                    using var icone=new Bitmap(144,144,PixelFormat.Format32bppArgb);
                    using(var g=Graphics.FromImage(icone))Tableau.Logo(g,144);
                    icone.Save(Path.Combine("docs","icone.png"),ImageFormat.Png);
                }
                vue.Reduire();Application.DoEvents();
                verifier(vue.WindowState==FormWindowState.Minimized && vue.ShowInTaskbar,"réduction dans la barre des tâches");
                Montrer();barre.Checked=false;Application.DoEvents();
                verifier(!vue.ShowInTaskbar && !registre.BarreDesTaches && vue.Visible,"barre désactivée");
                vue.Reduire();Application.DoEvents();
                verifier(!vue.Visible,"fenêtre masquée près de l’horloge");
                Montrer();
                filtre.SelectedIndex=6;
                prepare.PerformClick();
                verifier(demande==null && prepare.Text==Langue.T("amd"),"pas de formulaire Radeon pour le chipset");
                verifier(liste.Items.Count==1 && ((Rapport)liste.SelectedItem).Familles.Contains("chipset"),"filtre CPU et chipset");
                Capture(vue,"diagnostic");
                barre.Checked=true;Application.DoEvents();
                verifier(vue.ShowInTaskbar && registre.BarreDesTaches,"restauration du bouton");
                filtre.SelectedIndex=1;verifier(liste.Items.Count==2,"filtre GPU");
                filtre.SelectedIndex=3;verifier(liste.Items.Count==0 && liste.SelectedItem==null,"filtre vide");
                filtre.SelectedIndex=0;verifier(liste.Items.Count==5,"retour à tous les incidents");
                Langues.Verifier(vue,liste,filtre,registre,Capture,verifier);
                Langue.Choisir("");
            }catch(Exception ex){erreur=ex;}
        }){IsBackground=true};
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        if(!thread.Join(20000))throw new Exception("Délai du test de fenêtre dépassé.");
        if(erreur!=null)throw erreur;
    }
}
