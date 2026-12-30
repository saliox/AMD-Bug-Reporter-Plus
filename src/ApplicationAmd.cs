// AMD Bug Reporter+ | Diffusion gratuite, revente interdite. Voir LICENSE.
using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Automation;

namespace AmdBugReporter
{
    internal partial class Champs
    {
        const string NomManuel="textBoxAffectedApps";
        static bool Autre(string nom)=>string.Equals(nom,"Autre application",StringComparison.OrdinalIgnoreCase) ||
            string.Equals(nom,"Other Application",StringComparison.OrdinalIgnoreCase);
        [StructLayout(LayoutKind.Sequential)] struct Zone {public int X,Y,Largeur,Hauteur;}
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h,out Zone zone);

        void ClicListe(IntPtr h,int x,int y)
        {
            Exiger(IsWindowVisible(h) && IsWindowEnabled(h) && GetClientRect(h,out var zone)
                && x>=0 && y>=0 && x<zone.Largeur && y<zone.Hauteur,"Liste AMD inaccessible.");
            var point=new IntPtr((y<<16)|x);
            Msg(h,0x201,1,point);
            Msg(h,0x202,0,point);
        }

        // The text box inside the picker is a search filter. AMD only creates
        // the field for a custom application after Other Application is selected.
        void ChoisirAutre()
        {
            var h=Ctrl("selecteur");
            var racine=AutomationElement.FromHandle(fen);
            Exiger(GetClientRect(h,out var zone) && zone.Largeur>50 && zone.Hauteur>10,"Sélecteur AMD absent.");
            ClicListe(h,zone.Largeur-11,zone.Hauteur/2);
            var filtre=new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.ListItem);
            AutomationElement[] autres=Array.Empty<AutomationElement>();
            for(int i=0;i<10 && autres.Length==0;i++){
                Thread.Sleep(100);
                autres=racine.FindAll(TreeScope.Descendants,filtre).Cast<AutomationElement>()
                    .Where(e=>e.Current.ProcessId==pid && !e.Current.IsOffscreen && Autre(e.Current.Name)).ToArray();
            }
            Exiger(autres.Length==1,"Option Autre application absente ou ambiguë.");
            var item=autres[0];
            var liste=TreeWalker.ControlViewWalker.GetParent(item);
            Exiger(liste!=null && liste.Current.ProcessId==pid && liste.Current.ControlType==ControlType.List,
                "Liste des applications non reconnue.");
            var menu=new IntPtr(liste.Current.NativeWindowHandle);
            Verifier(menu);
            var rect=liste.Current.BoundingRectangle;
            var ligne=item.Current.BoundingRectangle;
            Exiger(rect.Contains(ligne) && ligne.Height>0 && ligne.Width>0 && GetClientRect(menu,out zone),
                "Option Autre application hors écran.");
            int x=(int)((ligne.Left-rect.Left+ligne.Width/2)*zone.Largeur/rect.Width);
            int y=(int)((ligne.Top-rect.Top+ligne.Height/2)*zone.Hauteur/rect.Height);
            int index=Msg(menu,0x1a9,0,new IntPtr((y<<16)|x)); // LB_ITEMFROMPOINT
            var lignes=liste.FindAll(TreeScope.Descendants,filtre);
            Exiger(index>=0 && index<lignes.Count && Autre(lignes[index].Current.Name),
                "Position de l’option Autre application non vérifiée.");
            ClicListe(menu,x,y);
            for(int i=0;i<10;i++){
                Thread.Sleep(100);
                var nom=racine.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.AutomationIdProperty,NomManuel));
                if(nom==null || nom.Current.ProcessId!=pid || nom.Current.ControlType!=ControlType.Edit || nom.Current.NativeWindowHandle==0)continue;
                ctrls[NomManuel]=new IntPtr(nom.Current.NativeWindowHandle);
                if(Autre(Lire("jeu")) && IsWindowVisible(Ctrl(NomManuel)))return;
            }
            throw new InvalidOperationException("Champ du nom de l’application introuvable.");
        }

        internal void RenseignerNom(string nom)
        {
            Exiger(Autre(Lire("jeu")) && IsWindowVisible(Ctrl(NomManuel)),"Choix manuel AMD absent.");
            Defaut(NomManuel,"Veuillez saisir le nom de l’application qui été touchée.",
                "Veuillez saisir le nom de l’application qui a été touchée.",
                "Please enter the name of the affected application.",
                "Please enter the name of the application that was affected.");
            Ecrire(NomManuel,nom);
            VerifierNom(nom);
        }
        void VerifierNom(string nom)
        {
            Exiger(Autre(Lire("jeu")) && IsWindowVisible(Ctrl(NomManuel)) && !string.IsNullOrWhiteSpace(nom)
                && Lire(NomManuel)==nom,"L’application renseignée a changé.");
        }
    }
}
