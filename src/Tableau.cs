// Sentinelle | Diffusion gratuite, revente interdite. Voir LICENSE.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace Sentinelle
{
    internal sealed class Tableau:Form
    {
        static Color C(string code)=>ColorTranslator.FromHtml("#"+code);
        static readonly Color Encre=C("172334"), Gris=C("53647A"), Fond=C("F3F5F9"), Trait=C("E0E5EC"), Accent=C("BB2342"), Vert=C("08725D"), Ambre=C("8D4B0E");
        static readonly CultureInfo Fr=CultureInfo.GetCultureInfo("fr-FR");
        static Font F(float n,bool gras=false)=>new Font(gras?"Segoe UI Semibold":"Segoe UI",n,FontStyle.Regular,GraphicsUnit.Point);
        readonly Label config, derniere, etat, titre, raison, preuves, explication, bilan, etatAuto, temps, conseil, statut, compteur;
        readonly Button copier, amd;
        readonly ListBox liste;
        readonly CheckBox auto, demarrage, barre;
        readonly Font ligne=F(10.2f,true), secondaire=F(9.2f), code=new Font("Consolas",9.6f,FontStyle.Bold);
        readonly Panel fondEtat, symbole;
        readonly ComboBox filtre;
        readonly Timer retour=new(){Interval=2400};
        bool miseAJour;
        string cleListe="";
        List<Rapport> rapports=new();
        public ReperesLocaux Reperes {get;set;}=new();
        public event Action<bool> ChangerMode,ChangerDemarrage,ChangerBarre;
        public event Action Quitter,Ouvrir;

        sealed class Surface:Panel
        {
            public Surface(){DoubleBuffered=true; ResizeRedraw=true;}
            public int Rayon=12;
            public Color Bord=Trait;
            protected override void OnPaintBackground(PaintEventArgs e)
            {
                if(Rayon<=0){base.OnPaintBackground(e);return;}
                var g=e.Graphics;
                g.Clear(Parent?.BackColor??Fond);
                g.SmoothingMode=SmoothingMode.AntiAlias;
                using var trace=Arrondi(.5f,.5f,Width-1.5f,Height-1.5f,Rayon*DeviceDpi/96f);
                using var fond=new SolidBrush(BackColor);
                g.FillPath(fond,trace);
                using var bord=new Pen(Bord);
                g.DrawPath(bord,trace);
            }
        }
        sealed class Commande:Button
        {
            public bool Principal;
            bool survol;
            public Commande(){FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;DoubleBuffered=true;Cursor=Cursors.Hand;}
            protected override void OnMouseEnter(EventArgs e){survol=true;Invalidate();base.OnMouseEnter(e);}
            protected override void OnMouseLeave(EventArgs e){survol=false;Invalidate();base.OnMouseLeave(e);}
            protected override void OnPaint(PaintEventArgs e)
            {
                var g=e.Graphics;g.Clear(Parent.BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;
                var couleur=Principal?(survol?C("30445E"):Encre):(survol?C("EDF1F7"):Color.White);
                using var p=Arrondi(.5f,.5f,Width-1.5f,Height-1.5f,7*DeviceDpi/96f);
                using var b=new SolidBrush(!Enabled?Fond:couleur);
                using var bord=new Pen(Principal&&Enabled?couleur:C("CBD4E0"));
                g.FillPath(b,p);g.DrawPath(bord,p);
                TextRenderer.DrawText(g,Text,Font,ClientRectangle,!Enabled?Gris:Principal?Color.White:Encre,TextFormatFlags.NoPrefix|TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter);
                if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-5,-5));
            }
        }
        public Tableau()
        {
            SuspendLayout();
            AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);
            BackColor=Fond; ForeColor=Encre; Font=F(10); DoubleBuffered=true;
            Text="Sentinelle"; StartPosition=FormStartPosition.CenterScreen;
            Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath)??SystemIcons.Application;
            ClientSize=new Size(948,640); FormBorderStyle=FormBorderStyle.FixedSingle; MaximizeBox=false;
            AutoScroll=true;
            var haut=new Surface{Bounds=new Rectangle(0,0,948,100),BackColor=C("152233"),Rayon=0};
            Controls.Add(haut);
            haut.Paint+=(s,e)=>Banniere(e.Graphics,haut.Width/948f);
            Libelle(haut,"Sentinelle",91,17,430,36,18,true,Color.White);
            config=Libelle(haut,"Lecture de la configuration…",93,54,437,24,9.7f,false,C("C7D3E5"));
            etat=Libelle(haut,"",698,23,222,25,10.6f,true,C("7BE7C2"),ContentAlignment.MiddleRight);
            derniere=Libelle(haut,"",683,51,237,24,9.3f,false,C("C7D3E5"),ContentAlignment.MiddleRight);

            var prefs=Bloc(23,117,902,76);
            prefs.Paint+=(s,e)=>{var k=prefs.Width/902f; using var p=new Pen(Trait);e.Graphics.DrawLine(p,571*k,15*k,571*k,61*k);};
            auto=new CheckBox{Appearance=Appearance.Button,FlatStyle=FlatStyle.Flat,Bounds=new Rectangle(21,25,46,26),Cursor=Cursors.Hand,AccessibleName="Envoi automatique à AMD"};
            auto.FlatAppearance.BorderSize=0;auto.Paint+=(s,e)=>Interrupteur(e.Graphics,auto);
            auto.CheckedChanged+=(s,e)=>{if(!miseAJour)ChangerMode?.Invoke(auto.Checked);};
            prefs.Controls.Add(auto);
            var lib=Libelle(prefs,"Envoi automatique à AMD",80,12,458,25,11,true);
            lib.Cursor=Cursors.Hand;lib.Click+=(s,e)=>auto.Checked=!auto.Checked;
            etatAuto=Libelle(prefs,"",80,37,478,30,9.25f,false,Gris);
            demarrage=new CheckBox{Text="Lancer avec Windows",Bounds=new Rectangle(596,9,297,27),Font=F(10,true),Cursor=Cursors.Hand,ForeColor=Encre};
            demarrage.CheckedChanged+=(s,e)=>{if(!miseAJour)ChangerDemarrage?.Invoke(demarrage.Checked);};
            prefs.Controls.Add(demarrage);
            barre=new CheckBox{Name="barre",Text="Afficher dans la barre des tâches",Bounds=new Rectangle(596,39,297,27),Font=F(10,true),Cursor=Cursors.Hand,ForeColor=Encre,Checked=true};
            barre.CheckedChanged+=(s,e)=>{if(!miseAJour)ChangerBarre?.Invoke(barre.Checked);};
            prefs.Controls.Add(barre);

            var gauche=Bloc(23,210,375,374);
            titre=Libelle(gauche,"Historique",16,11,110,33,12.5f,true);
            compteur=Libelle(gauche,"",125,15,42,25,10,true,Gris);
            filtre=new ComboBox{Bounds=new Rectangle(194,15,164,29),Font=F(9.6f),DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat,AccessibleName="Filtrer les incidents",Cursor=Cursors.Hand,ForeColor=Encre};
            filtre.Items.AddRange(new[]{"Tous les incidents","Incidents GPU","Écrans noirs","À vérifier","Locaux uniquement","Logiciels AMD","CPU et chipset","Installation"});
            filtre.SelectedIndex=0;
            filtre.SelectedIndexChanged+=(s,e)=>ActualiserListe();
            gauche.Controls.Add(filtre);
            liste=new ListBox{Bounds=new Rectangle(1,56,373,310),BorderStyle=BorderStyle.None,BackColor=Color.White,
                DrawMode=DrawMode.OwnerDrawFixed, IntegralHeight=false, ItemHeight=62,Font=F(10),AccessibleName="Liste des incidents"};
            liste.DrawItem+=DessinerLigne;
            liste.SelectedIndexChanged+=(s,e)=>{if(!miseAJour)Detail();};
            gauche.Controls.Add(liste);
            gauche.Paint+=(s,e)=>{var k=gauche.Width/375f;using var pen=new Pen(Trait);e.Graphics.DrawLine(pen,1,55*k,gauche.Width-1,55*k);};
            var droite=Bloc(415,210,510,374);
            Libelle(droite,"Détail de l’incident",19,11,232,33,12.5f,true);
            temps=Libelle(droite,"",247,14,242,28,9.4f,false,Gris,ContentAlignment.MiddleRight);
            droite.Paint+=(s,e)=>{var k=droite.Width/510f;using var pen=new Pen(Trait);e.Graphics.DrawLine(pen,1,55*k,droite.Width-1,55*k);};
            preuves=Libelle(droite,"",20,66,470,27,9.7f,true,Accent);
            raison=Libelle(droite,"",18,94,474,55,14.4f,true,Encre,ContentAlignment.TopLeft);
            explication=Libelle(droite,"",20,156,470,52,10,false,Gris,ContentAlignment.TopLeft);
            fondEtat=new Surface{Bounds=new Rectangle(20,217,470,79),BackColor=Fond,Rayon=9,Bord=Fond};droite.Controls.Add(fondEtat);
            symbole=new Panel{Bounds=new Rectangle(13,14,24,24)};
            fondEtat.Controls.Add(symbole);
            symbole.Paint+=(s,e)=>SymboleStatut(e.Graphics,symbole.Width/24f,statut.ForeColor);
            statut=Libelle(fondEtat,"",45,7,416,24,10.3f,true,Gris);
            bilan=Libelle(fondEtat,"",45,32,412,42,9.4f,false,Gris,ContentAlignment.TopLeft);
            copier=Bouton(droite,"Copier le rapport",20,314,183,40,true);
            copier.Click+=(s,e)=>{
                if(liste.SelectedItem is Rapport r) {
                    try {Clipboard.SetText(r.Composer().ToString());copier.Text="Rapport copié";}
                    catch {copier.Text="Réessayer";}
                    retour.Stop();retour.Start();
                }
            };
            retour.Tick+=(s,e)=>{retour.Stop();copier.Text="Copier le rapport";};
            amd=Bouton(droite,"Ouvrir l’outil AMD",215,314,181,40,false);
            amd.Click+=(s,e)=>Ouvrir?.Invoke();
            conseil=Libelle(this,"",23,596,790,30,9.4f,false,Gris);
            var fermer=Bouton(this,"Quitter",836,595,88,32,false);
            fermer.Click+=(s,e)=>Quitter?.Invoke();
            Detail();ResumeLayout(true);
        }
        public void AppliquerBarre(bool visible)
        {
            if(!visible && WindowState==FormWindowState.Minimized)Hide();
            ShowInTaskbar=visible;
        }
        public void Reduire()
        {
            if(ShowInTaskbar)WindowState=FormWindowState.Minimized;
            else Hide();
        }
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if(!ShowInTaskbar && WindowState==FormWindowState.Minimized && Visible)Hide();
        }
        Panel Bloc(int x,int y,int w,int h)
        {
            var p=new Surface{Bounds=new Rectangle(x,y,w,h),BackColor=Color.White};
            Controls.Add(p);return p;
        }
        static Label Libelle(Control parent,string texte,int x,int y,int w,int h,float taille,bool gras=false,Color? couleur=null,ContentAlignment align=ContentAlignment.MiddleLeft)
        {
            var l=new Label{Bounds=new Rectangle(x,y,w,h),Text=texte,Font=F(taille,gras),ForeColor=couleur??Encre,AutoEllipsis=true,TextAlign=align,UseMnemonic=false};
            parent.Controls.Add(l);return l;
        }
        static Button Bouton(Control p,string texte,int x,int y,int w,int h,bool principal)
        {
            var b=new Commande{Bounds=new Rectangle(x,y,w,h),Text=texte,Font=F(9.8f,true),Principal=principal};
            p.Controls.Add(b);return b;
        }
        static GraphicsPath Arrondi(float x,float y,float l,float h,float r)
        {
            var p=new GraphicsPath();
            p.AddArc(x,y,2*r,2*r,180,90);p.AddArc(x+l-2*r,y,2*r,2*r,270,90);
            p.AddArc(x+l-2*r,y+h-2*r,2*r,2*r,0,90);p.AddArc(x,y+h-2*r,2*r,2*r,90,90);p.CloseFigure();return p;
        }
        internal static void Logo(Graphics g,float largeur)
        {
            var sauvegarde=g.Save();g.SmoothingMode=SmoothingMode.AntiAlias;g.ScaleTransform(largeur/48,largeur/48);
            using var forme=Arrondi(0,0,47.5f,47.5f,11);
            using var fond=new LinearGradientBrush(new Rectangle(0,0,48,48),C("F04B60"),C("BB1F40"),60);
            using var trait=new Pen(Color.White,3.8f){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round};
            g.FillPath(fond,forme);
            g.DrawLines(trait,new[]{new PointF(7,25),new PointF(14,25),new PointF(20,12),new PointF(27,36),new PointF(33,22),new PointF(40,22)});
            g.Restore(sauvegarde);
        }
        static void Banniere(Graphics g,float k)
        {
            var s=g.Save();g.ScaleTransform(k,k);g.SmoothingMode=SmoothingMode.AntiAlias;
            using var grille=new Pen(C("223346"),1f);
            for(int y=15;y<99;y+=14)for(int x=534;x<682;x+=14)g.DrawLine(grille,x,y,x+1,y);
            using var degrade=new LinearGradientBrush(new Rectangle(526,0,168,100),C("223246"),C("223246"),0f);
            degrade.InterpolationColors=new ColorBlend{Colors=new[]{C("223246"),C("EF6176"),C("223246")},Positions=new[]{0f,.48f,1f}};
            using var courbe=new Pen(degrade,2.1f){LineJoin=LineJoin.Round};
            g.DrawLines(courbe,new[]{new Point(528,52),new Point(566,52),new Point(573,46),new Point(581,58),new Point(589,52),new Point(600,52),new Point(609,28),new Point(620,75),new Point(628,48),new Point(636,52),new Point(654,52),new Point(663,44),new Point(670,52),new Point(692,52)});
            g.TranslateTransform(26,23);Logo(g,54);g.Restore(s);
        }
        static void Interrupteur(Graphics g,CheckBox c)
        {
            g.Clear(Color.White);g.SmoothingMode=SmoothingMode.AntiAlias;
            using var p=Arrondi(0,0,c.Width-1,c.Height-1,(c.Height-1)/2f);
            using var b=new SolidBrush(c.Checked?Vert:C("75849A"));
            g.FillPath(b,p);
            g.FillEllipse(Brushes.White,c.Checked?c.Width-c.Height+3:3,3,c.Height-7,c.Height-7);
        }
        static void SymboleStatut(Graphics g,float k,Color couleur)
        {
            g.SmoothingMode=SmoothingMode.AntiAlias;g.ScaleTransform(k,k);
            using var t=new Pen(couleur,1.9f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
            g.DrawEllipse(t,2,2,19,19);
            if(couleur==Vert)g.DrawLines(t,new[]{new Point(7,12),new Point(10,15),new Point(16,8)});
            else if(couleur==Ambre)g.DrawLines(t,new[]{new Point(11,6),new Point(11,12),new Point(15,14)});
            else {g.DrawLine(t,11,7,11,12);g.DrawLine(t,11,16,11.1f,16);}
        }

        static bool Ecran(Rapport r)=>r.Familles.Contains("ecran")&&!r.Familles.Contains("video");
        static string Court(Rapport r)
        {
            if(r.Familles.Contains("arret"))return "Arrêt de Windows";
            if(ReperesLocaux.Delai(r))return "Délai du moteur GPU";
            if(r.Familles.Contains("video"))return r.Sources.Any(s=>s.EndsWith("0x1B0")||s.EndsWith("0x187")||s.EndsWith("0x142"))?"Incident graphique":"Délai du pilote";
            if(r.Familles.Contains("app"))return r.Application==""?"Plantage Radeon":r.Application;
            if(r.Familles.Contains("amd"))return "Diagnostic AMD";
            if(r.Familles.Contains("dxg"))return "Diagnostic DirectX";
            if(r.Familles.Contains("ecran"))return "Diagnostic d’écran noir";
            if(r.Familles.Contains("ryzen"))return "AMD Ryzen Master";
            if(r.Familles.Contains("chipset"))return "Chipset AMD";
            if(r.Familles.Contains("processeur"))return "Processeur AMD";
            if(r.Familles.Contains("materiel"))return "Périphérique AMD";
            if(r.Familles.Contains("installation"))return "Installation AMD";
            return "Diagnostic AMD";
        }
        static void Pictogramme(Graphics g, bool ecran, float y, float k)
        {
            var s=g.Save();g.SmoothingMode=SmoothingMode.AntiAlias;g.TranslateTransform(15*k,y+14*k);g.ScaleTransform(k,k);
            using var carre=Arrondi(0,0,34,34,9);
            using var f=new SolidBrush(ecran?C("EAE9FF"):C("FCE6EA"));
            using var t=new Pen(ecran?C("5E53A6"):Accent,1.7f){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round};
            g.FillPath(f,carre);
            if(ecran){
                using var boite=Arrondi(8,9,18,13,2);
                g.DrawPath(t,boite);g.DrawLine(t,17,22,17,25);g.DrawLine(t,13,25,21,25);
            } else {
                g.DrawLines(t,new[]{new Point(7,18),new Point(12,18),new Point(15,10),new Point(19,24),new Point(22,16),new Point(27,16)});
            }
            g.Restore(s);
        }
        static Color Couleur(Statut e)=>e switch{Statut.Echec or Statut.AVerifier=>Accent,Statut.Confirme=>Vert,Statut.EnAttente or Statut.Demande=>Ambre,_=>Gris};
        void DessinerLigne(object s,DrawItemEventArgs e)
        {
            if(e.Index<0||e.Index>=liste.Items.Count)return;
            var r=(Rapport)liste.Items[e.Index];var choisi=(e.State&DrawItemState.Selected)!=0;
            var g=e.Graphics;var rect=e.Bounds;var k=rect.Height/62f;
            using var fond=new SolidBrush(choisi?C("FFF3F5"):Color.White);
            using var marque=new SolidBrush(Accent);
            using var bord=new Pen(Trait);
            g.FillRectangle(fond,rect);
            if(choisi)g.FillRectangle(marque,rect.X,rect.Y,3*k,rect.Height);
            if(e.Index>0)g.DrawLine(bord,rect.X,rect.Y,rect.Right,rect.Y);
            Pictogramme(g,Ecran(r),rect.Y,k);
            void Texte(string x,Font f,Color couleur,int y,int h,bool droite=false)
            {
                var place=new Rectangle(rect.X+(int)(58*k),rect.Y+(int)(y*k),rect.Width-(int)(71*k),(int)(h*k));
                if(droite){place.X=place.Right-(int)(107*k);place.Width=(int)(107*k);}else place.Width-=(int)(90*k);
                TextRenderer.DrawText(g,x,f,place,couleur,TextFormatFlags.NoPrefix|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|(droite?TextFormatFlags.Right:0));
            }
            var detail=r.Sources.FirstOrDefault(x=>x.StartsWith("LiveKernelEvent "))?.Split(' ').Last()??"";
            if(Ecran(r)&&r.Sources.Count==2 && r.Sources.Any(x=>x.EndsWith("0x1A8")) && r.Sources.Any(x=>x.EndsWith("0x1B8")))detail="1A8 + 1B8";
            var classe=Reperes.Etat(r);
            Texte(Court(r),ligne,Encre,7,23);
            Texte(r.Quand.ToLocalTime().ToString("dd MMM  ·  HH:mm",Fr),secondaire,Gris,31,23);
            Texte(detail,code,Gris,7,23,true);
            string nom=Reperes.Groupe(r)?classe switch{Statut.Confirme=>"Lot confirmé",Statut.AVerifier=>"Non envoyé",Statut.Echec=>"Échec du lot",_=>"Non confirmé"}:r.NomEtat();
            Texte(nom,secondaire,Couleur(classe),31,23,true);
        }
        void Detail()
        {
            var r=liste.SelectedItem as Rapport;
            copier.Enabled=r!=null;if(!retour.Enabled)copier.Text="Copier le rapport";
            temps.Text=r==null?"":r.Quand.ToLocalTime().ToString("dd MMMM yyyy   ·   HH:mm",Fr);
            raison.Text=r==null?(rapports.Count==0?"Aucun incident enregistré":"Aucun incident pour ce filtre"):
                ReperesLocaux.Delai(r)?"Le moteur graphique n’a pas répondu à temps":r.Raison;
            var hauteur=TextRenderer.MeasureText(raison.Text,raison.Font,new Size(raison.Width-6,500),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height;
            explication.Top=raison.Top+Math.Min(raison.Height,hauteur)+(int)(10*DeviceDpi/96f);
            explication.Height=Math.Max(1,fondEtat.Top-explication.Top-(int)(3*DeviceDpi/96f));
            preuves.ForeColor=r!=null&&Ecran(r)?C("5E53A6"):Accent;
            preuves.Text=r==null?"SURVEILLANCE LOCALE":string.Join("   /   ",r.Sources);
            explication.Text=r==null&&rapports.Count>0?"Change le filtre pour retrouver les autres incidents.":Reperes.Contexte(r,rapports);
            var classe=r==null?Statut.Local:Reperes.Etat(r);
            var couleur=Couleur(classe);
            var fond=couleur==Ambre?C("FFF3DF"):couleur==Vert?C("E2F6EE"):couleur==Accent?C("FCECEF"):Fond;
            fondEtat.BackColor=fond; ((Surface)fondEtat).Bord=fond;
            symbole.Invalidate();statut.ForeColor=couleur;
            statut.Text=r?.NomEtat()??"Fonctionnement";
            bilan.Text=r?.Note??"L’outil AMD joint la configuration matérielle et logicielle aux rapports envoyés.";
            if(r!=null&&Reperes.Groupe(r)){
                statut.Text=classe switch{Statut.Confirme=>"Envoi groupé confirmé",Statut.AVerifier=>"Rapport non envoyé",Statut.Echec=>"Échec de l’envoi groupé",_=>"Réception non confirmée"};
                bilan.Text=classe==Statut.AVerifier
                    ?"AMD indique que le rapport de "+Reperes.Nombre(r)+" entrées n’est pas parti. Renvoi automatique bloqué."
                    :Reperes.Nombre(r)+" entrées réunies dans un seul rapport AMD. Aucun renvoi automatique prévu.";
            } else if(r!=null && classe==Statut.Historique){
                statut.Text="Historique local";bilan.Text="Cet incident est antérieur à la surveillance ou trop ancien pour un envoi automatique.";
            }
        }
        void ActualiserListe()
        {
            var filtreActif=filtre.SelectedIndex;
            var selection=rapports.Where(x=>filtreActif switch{
                1=>x.Familles.Any(f=>f is "video" or "arret" or "amd" or "dxg"),
                2=>x.Familles.Contains("ecran"),
                3=>Reperes.Etat(x) is Statut.Demande or Statut.AVerifier or Statut.Echec,
                4=>Reperes.Etat(x) is Statut.Historique or Statut.Local,
                5=>x.Familles.Any(f=>f is "app" or "ryzen"),
                6=>x.Familles.Any(f=>f is "processeur" or "chipset" or "materiel"),
                7=>x.Familles.Contains("installation") || x.Sources.Contains("MsiInstaller 11708"),
                _=>true
            }).ToArray();
            compteur.Text=selection.Length.ToString();
            string cle=string.Join("|",selection.Select(t=>t.Id));
            if(cle!=cleListe)
            {
                var ancien=liste.SelectedItem;
                liste.BeginUpdate();liste.Items.Clear();liste.Items.AddRange(selection);
                if(ancien!=null && liste.Items.Contains(ancien))liste.SelectedItem=ancien;
                else if(liste.Items.Count>0)liste.SelectedIndex=0;
                liste.EndUpdate();cleListe=cle;
            }
            liste.Invalidate();Detail();
        }
        public void Actualiser(Registre suivi,Machine m,DateTime lecture,string erreur,bool lance)
        {
            miseAJour=true;
            try
            {
                config.Text=m==null?"Lecture de la configuration…":!m.Radeon?(m.ProcesseurAmd?"Processeur AMD   ·   Suivi local":"Carte Radeon non détectée"):m.Carte+"   ·   Pilote "+m.Pilote;
                etat.Text=erreur!=""?"●  À vérifier":lecture==default?"Initialisation…":"●  Surveillance active";
                etat.ForeColor=erreur!=""?C("FFBF91"):C("7BE7C2");
                derniere.Text=lecture==default?"": "Dernière lecture à "+lecture.ToLocalTime().ToString("HH:mm:ss");
                auto.Checked=suivi.Automatique;demarrage.Checked=lance;
                barre.Checked=suivi.BarreDesTaches;
                conseil.Text=suivi.BarreDesTaches?"La croix réduit Sentinelle dans la barre des tâches. Le suivi continue.":"La croix masque Sentinelle. Rouvre-la avec son icône près de l’horloge.";
                etatAuto.Text=erreur!=""?erreur:auto.Checked?"Incidents Radeon admissibles et configuration du PC.":"Les nouveaux rapports restent sur ce PC.";
                rapports=suivi.Rapports;
                ActualiserListe();
            }finally{miseAJour=false;}
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing){retour.Dispose();ligne.Dispose();secondaire.Dispose();code.Dispose();}
            base.Dispose(disposing);
        }
    }
}
