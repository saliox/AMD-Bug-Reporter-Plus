// AMD Bug Reporter+ | Diffusion gratuite, revente interdite. Voir LICENSE.
using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using static AmdBugReporter.Langue;

namespace AmdBugReporter
{
    internal enum Rubrique { Signaler, Nouveautes, Consentement }

    // Seuls des liens fixes vers le projet sont ouverts, sur demande de l’utilisateur.
    // Les fiches, données du PC et journaux ne sont jamais passés au navigateur.
    internal sealed class Panneau:Form
    {
        public const string Depot="https://github.com/saliox/AMD-Bug-Reporter-Plus";
        public static string Formulaire=>Depot+"/issues/new?template=bug.yml&version="+Langue.Version;
        internal readonly Button Principal,Secondaire,Retour;
        internal static DialogResult Ouvrir(Form parent,Rubrique mode)
        {
            using var vue=new Panneau(mode);
            vue.Icon=parent.Icon;
            return vue.ShowDialog(parent);
        }

        public Panneau(Rubrique mode,Action<string> ouvrir=null,Actualiseur mises=null)
        {
            SuspendLayout();
            AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);
            StartPosition=FormStartPosition.CenterParent;
            FormBorderStyle=FormBorderStyle.FixedDialog;
            MaximizeBox=false;MinimizeBox=false;ShowInTaskbar=false;
            BackColor=Color.White;ForeColor=Color.FromArgb(23,35,52);
            bool bug=mode==Rubrique.Signaler,infos=mode==Rubrique.Nouveautes;
            Text=Langue.Produit+"   ·   "+T(bug?"bug":infos?"news":"auto");
            var gris=Color.FromArgb(75,93,115);
            var rouge=Color.FromArgb(177,29,60);
            int largeur=566;
            var haut=new Panel{Bounds=new Rectangle(0,0,largeur,75),BackColor=Color.FromArgb(21,34,51)};
            Controls.Add(haut);
            haut.Paint+=(s,e)=>{var k=haut.Width/(float)largeur;e.Graphics.TranslateTransform(20*k,17*k);Tableau.Logo(e.Graphics,40*k);};
            Tableau.Libelle(haut,T(bug?"bug":infos?"news":"auto"),74,15,392,44,14.4f,true,Color.White);
            Tableau.Libelle(haut,"v"+Langue.Version,464,18,80,38,10,true,Color.FromArgb(197,215,230),ContentAlignment.MiddleRight);
            int y=93;
            void Ligne(string texte,bool titre=false)
            {
                var l=Tableau.Libelle(this,texte,24,y,largeur-48,24,titre?11.2f:10.4f,titre,titre?rouge:gris,ContentAlignment.TopLeft);
                int h=TextRenderer.MeasureText(texte,l.Font,new Size(l.Width-10,800),
                    TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix|TextFormatFlags.TextBoxControl).Height;
                l.Height=Math.Max(22,h+4);y+=l.Height+(titre?4:15);
            }
            if(infos){
                Ligne(Langue.Version+"    ·    "+T("current"),true);
                Ligne(T("v153"));
                Ligne("1.5.2",true);
                Ligne(T("v152"));
                var opt=new CheckBox{Name="maj",Text=T("updateAuto"),Checked=mises?.Auto??true,
                    Bounds=new Rectangle(24,y,510,28),ForeColor=ForeColor,Font=new Font("Segoe UI",10.2f,FontStyle.Bold)};
                Controls.Add(opt);
                y+=30;
                var info=Tableau.Libelle(this,"",24,y,303,62,9.7f,false,gris);
                var verifier=Tableau.Bouton(this,"",338,y+10,204,39,false);
                verifier.Name="verifier";
                void Rafraichir(){
                    opt.Checked=mises?.Auto??true;
                    info.Text=mises?.Message??T("updateHint");
                    verifier.Text=T(mises?.Prete==null?"updateCheck":"updateRestart");
                    verifier.Enabled=mises!=null && !mises.EnCours;
                }
                if(mises!=null){
                    mises.Changement+=Rafraichir;
                    Disposed+=(s,e)=>mises.Changement-=Rafraichir;
                    opt.Click+=(s,e)=>mises.Basculer(opt.Checked);
                    verifier.Click+=async(s,e)=>{
                        if(mises.Prete==null)await mises.Verifier();
                        else DialogResult=DialogResult.Retry;
                    };
                }
                Rafraichir();
                y+=76;
            } else if(bug){
                Ligne(T("issueLead"),true);
                Ligne(T("issueHelp"));
                Ligne(T("public"),true);
                Ligne(T("private"));
            } else {
                Ligne(T("consent"));
                Ligne(T("systemInfo"));
            }
            var pied=new Panel{BackColor=Color.FromArgb(243,245,249),Bounds=new Rectangle(0,y,largeur,69)};
            Controls.Add(pied);
            Retour=Tableau.Bouton(pied,T(bug||infos?"close":"cancel"),17,16,104,37,false);
            Retour.DialogResult=DialogResult.Cancel;
            CancelButton=Retour;
            Principal=Tableau.Bouton(pied,T(bug?"openIssue":infos?"latest":"activate"),344,16,204,37,true);
            if(bug||infos){
                Secondaire=Tableau.Bouton(pied,T(bug?"known":"log"),132,16,201,37,false);
                void Lien(string url){
                    try{
                        if(ouvrir!=null)ouvrir(url);
                        else Process.Start(new ProcessStartInfo(url){UseShellExecute=true})?.Dispose();
                    }catch{MessageBox.Show(this,T("openFail")+Environment.NewLine+url,Langue.Produit,MessageBoxButtons.OK,MessageBoxIcon.Warning);}
                }
                Principal.Click+=(s,e)=>Lien(bug?Formulaire:Depot+"/releases/latest");
                Secondaire.Click+=(s,e)=>Lien(Depot+(bug?"/issues":"/blob/main/CHANGELOG.md"));
            }else{
                Principal.DialogResult=DialogResult.Yes;
                AcceptButton=Retour;
            }
            ClientSize=new Size(largeur,pied.Bottom);
            ActiveControl=Retour;
            ResumeLayout(true);
        }
    }
}
