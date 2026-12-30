// AMD Bug Reporter+ | Diffusion gratuite, revente interdite. Voir LICENSE.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using AmdBugReporter;

internal static class Langues
{
    internal static void Verifier(Tableau vue,ListBox liste,ComboBox filtre,Registre registre,Action<Form,string> capture,Action<bool,string> ok)
    {
        foreach(string test in new[]{"fr-CA=fr","en-AU=en","it-IT=it","es-MX=es","pt-BR=pt","pt-PT=pt","de-AT=de","nl-BE=nl","pl-PL=pl","ru-RU=ru",
            "ja-JP=ja","ko-KR=ko","zh-TW=zh-Hant","zh-HK=zh-Hant","zh-Hant-MO=zh-Hant","zh-CN=zh-Hans","zh-SG=zh-Hans","zh-Hans=zh-Hans","sv-SE=en","=en"}){
            var pair=test.Split('=');
            ok(Langue.Resoudre(pair[0])==pair[1],"région "+pair[0]);
        }
        var selecteur=vue.Controls.OfType<ComboBox>().Single(c=>c.Name=="langue");
        var cles=new HashSet<string>(Langue.Cles("en"));
        var bouton=vue.Controls.OfType<Button>().Single(c=>c.Name=="signaler");
        var initial=liste.SelectedItem;
        var liens=new List<string>();
        var coupes=new List<string>();
        void VerifierBoutons(Control c){
            foreach(Control enfant in c.Controls){
                if(enfant is Button || enfant is CheckBox){
                    int marge=enfant is CheckBox?22:5;
                    if(TextRenderer.MeasureText(enfant.Text,enfant.Font).Width+marge>enfant.Width)
                        coupes.Add(Langue.Code+" "+enfant.Text);
                }
                VerifierBoutons(enfant);
            }
        }
        for(int i=0;i<Langue.Codes.Length;i++){
            string code=Langue.Codes[i];
            selecteur.SelectedIndex=i+1;
            Application.DoEvents();
            ok(Langue.Code==code && cles.SetEquals(Langue.Cles(code)),"catalogue "+code);
            ok(cles.All(k=>!string.IsNullOrWhiteSpace(Langue.T(k,1,2))),"libellés "+code);
            ok(filtre.Items[0].ToString()==Langue.T("all") && bouton.Text==Langue.T("bug"),"changement immédiat "+code);
            ok(vue.Text.Contains("AMD Bug Reporter+") && vue.Text.Contains(Langue.T("independent")),"nom et indépendance "+code);
            ok(liste.SelectedItem==initial && !registre.Automatique && registre.BarreDesTaches,"réglages et sélection préservés "+code);
            ok(((Rapport)initial).Composer().Description.Contains(Langue.T("gpuTitle")),"description "+code);
            VerifierBoutons(vue);
            foreach(var mode in new[]{Rubrique.Signaler,Rubrique.Nouveautes,Rubrique.Consentement}){
                var profilTest=Registre.Neuf(DateTime.UtcNow,false);
                using var mises=new Actualiseur(profilTest,()=>true,ct=>System.Threading.Tasks.Task.FromResult<MiseAJour>(null));
                using var panneau=new Panneau(mode,l=>liens.Add(l),mises){Opacity=0,StartPosition=FormStartPosition.Manual,Location=Point.Empty};
                panneau.Show();Application.DoEvents();
                VerifierBoutons(panneau);
                ok(panneau.Controls.OfType<Label>().All(l=>l.Bottom<=panneau.ClientSize.Height),"mise en page "+code);
                if(mode==Rubrique.Consentement){
                    ok(panneau.AcceptButton==panneau.Retour && panneau.CancelButton==panneau.Retour &&
                       panneau.Principal.DialogResult==DialogResult.Yes && panneau.Retour.DialogResult==DialogResult.Cancel,"consentement "+code);
                }else{
                    bool bug=mode==Rubrique.Signaler;
                    if(code=="en")capture(panneau,bug?"feedback":"news");
                    if(!bug){
                        var verifier=panneau.Controls.OfType<Button>().Single(b=>b.Name=="verifier");
                        var option=panneau.Controls.OfType<CheckBox>().Single(b=>b.Name=="maj");
                        verifier.PerformClick();Application.DoEvents();
                        ok(mises.Message==Langue.T("updateOk") && option.Checked && profilTest.DerniereVerification!=default,
                            "vérification manuelle "+code);
                        mises.Basculer(false);
                        ok(!option.Checked && mises.Message==Langue.T("updateOff") && !profilTest.Automatique,"mise à jour désactivable "+code);
                        verifier.Text=Langue.T("updateRestart");
                        VerifierBoutons(panneau);
                    }
                    int n=liens.Count;
                    panneau.Principal.PerformClick();panneau.Secondaire.PerformClick();
                    ok(liens.Count==n+2 && liens[n]==Panneau.Depot+(bug?"/issues/new?template=bug.yml&version="+Langue.Version:"/releases/latest") &&
                       liens[n+1]==Panneau.Depot+(bug?"/issues":"/blob/main/CHANGELOG.md"),"liens sans diagnostic "+code);
                }
                panneau.Close();
            }
        }
        ok(coupes.Count==0,"libellés à raccourcir • "+string.Join(" / ",coupes.Distinct()));
        selecteur.SelectedIndex=0;
        ok(Langue.Choix=="" && Langue.Code==Langue.Resoudre(CultureInfo.CurrentUICulture.Name),"retour à la langue Windows");
        string dir=Path.Combine(Path.GetTempPath(),"Sentinelle-Lang-"+Guid.NewGuid().ToString("N"));
        var stockage=new Stockage(dir);
        try{
            var profil=stockage.ChargerOuCreer(DateTime.UtcNow);
            ok(profil.LangueInterface=="" && !profil.Automatique,"profil automatique et local");
            profil.LangueInterface="ja";
            profil.BloquerMisesAJour=true;
            profil.DerniereVerification=new DateTime(2024,1,1,0,0,0,DateTimeKind.Utc);
            stockage.Sauver(profil);
            Langue.Choisir(stockage.Charger().LangueInterface);
            ok(Langue.Code=="ja","langue manuelle après redémarrage");
            var relu=stockage.Charger();
            ok(relu.BloquerMisesAJour && relu.DerniereVerification==profil.DerniereVerification,
                "mises à jour après redémarrage");
            Langue.Choisir("xx");
            ok(Langue.Choix=="","choix invalide");
            ok(relu.ResterActif && relu.IconeSeule && !relu.SuiviSuspendu,"suivi actif et fermeture près de l’horloge");
            ok(vue.FermerFenetre(relu) && !vue.Visible,"croix vers la zone de notification");
            vue.Show(); relu.IconeSeule=false;
            ok(vue.FermerFenetre(relu) && vue.WindowState==FormWindowState.Minimized,"croix vers la barre des tâches");
            vue.WindowState=FormWindowState.Normal; relu.ResterActif=false;
            ok(!vue.FermerFenetre(relu),"fermeture complète optionnelle");
            relu.ResterActif=relu.IconeSeule=true;
            using var signal=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset);
            using var controleur=new Controleur(stockage,relu,signal,true);
            var menu=controleur.MenuTest.Items;
            var pause=menu["pauseMonitor"];
            pause.PerformClick();
            ok(stockage.Charger().SuiviSuspendu && !relu.Automatique && pause.Text==Langue.T("resumeMonitor"),"pause par le menu");
            pause.PerformClick();
            ok(!relu.SuiviSuspendu && relu.RepriseSuivi!=default && !relu.Automatique,"reprise indépendante de l’envoi");
            menu["trayOnly"].PerformClick();
            menu["background"].PerformClick();
            var options=stockage.Charger();
            ok(!options.ResterActif && !options.IconeSeule && !menu["trayOnly"].Enabled,"options de fermeture conservées");
            menu["quit"].PerformClick();
            ok(controleur.Termine,"quitter depuis l’icône");
        }finally{
            if(File.Exists(stockage.Fichier))File.Delete(stockage.Fichier);
            if(Directory.Exists(dir))Directory.Delete(dir);
        }
    }
}
