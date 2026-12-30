// AMD Bug Reporter+ | Diffusion gratuite, revente interdite. Voir LICENSE.
using System;
using System.IO;
using System.Linq;
using AmdBugReporter;
internal static class AutoTests
{
    static int nb;
    static void Ok(bool ok,string nom)
    {
        if(!ok)throw new Exception("ÉCHEC • "+nom);
        nb++;
    }
    public static void Executer()
    {
        Couverture.Verifier(Ok);
        var m=new Machine{Carte="Radeon",Pilote="1.2.3",Windows="Windows 11",Radeon=true,UniquementAmd=true};
        var t=new DateTime(2024,05,15,12,00,00,DateTimeKind.Utc);
        Evenement Wer(string code, string id=null)
        {
            var e=new Evenement{Date=t,Journal="Application",Numero=1001,Fournisseur="Windows Error Reporting"};
            e.Champs["EventName"]="LiveKernelEvent";
            e.Champs["P1"]=code;
            e.Champs["ReportId"]=id??Guid.NewGuid().ToString();
            e.Champs["AttachedFiles"]=@"Z:\Exemples\anonyme\test.dmp";
            return e;
        }
        Trace TraceDe(Evenement e)=>Detection.Identifier(e,m);
        var w=Wer("141");
        var x=TraceDe(w);
        Ok(x.Eligible&&x.Source.EndsWith("141"),"141");
        var suiviPause=Registre.Neuf(t.AddSeconds(-1),true);
        suiviPause.Integrer(new[]{TraceDe(Wer("141"))},m,t);
        suiviPause.Suspendre(true,t.AddSeconds(1));
        Ok(suiviPause.Automatique && suiviPause.Suivant(t.AddMinutes(2))==null &&
            suiviPause.Rapports.Single().Etat==Statut.Local,"pause bloque aussi la file automatique");
        var pendant=TraceDe(Wer("141"));
        Ok(suiviPause.Integrer(new[]{pendant},m,t.AddMinutes(1))==0,"pas de collecte pendant la pause");
        suiviPause.Suspendre(false,t.AddMinutes(2));
        Ok(suiviPause.Integrer(new[]{pendant},m,t.AddMinutes(3))==0,"pas de rattrapage des incidents de pause");
        var apres=Wer("141");apres.Date=t.AddMinutes(4);
        suiviPause.Integrer(new[]{TraceDe(apres)},m,apres.Date);
        Ok(suiviPause.Suivant(t.AddMinutes(5))!=null,"reprise des incidents futurs");
        Ok(TraceDe(Wer("0x117")).Eligible,"117");
        Ok(TraceDe(Wer("1a8")).Eligible==false && !TraceDe(Wer("1B8")).Eligible,"écran noir seul");
        Ok(TraceDe(Wer("144"))==null,"USB");
        Ok(!TraceDe(Wer("141","")).Eligible,"identifiant absent");
        var amd=Wer("a2000002"); Ok(TraceDe(amd)==null,"événement constructeur inconnu");
        amd.Champs["AttachedFiles"]=@"C:\Windows\LiveKernelReports\AMD_REPORT_UM-"+t.ToLocalTime().ToString("yyyyMMdd-HHmm")+".dmp";
        Ok(TraceDe(amd).Eligible,"diagnostic AMD identifié");
        m.UniquementAmd=false;
        Ok(TraceDe(w)==null,"plusieurs constructeurs sans référence explicite à AMD");
        m.UniquementAmd=true;
        var d=new Evenement{Fournisseur="Display",Journal="System",Date=t.AddSeconds(3),Numero=4101,Donnees="amduw23g"};
        Ok(TraceDe(d).Eligible,"4101 AMD");
        d.Donnees="nvlddmkm";
        Ok(TraceDe(d)==null,"autre pilote");
        d.Donnees="amdwddmg";
        var k=new Evenement{Fournisseur="Microsoft-Windows-Kernel-Power",Journal="System",Date=t,Numero=41};
        k.Champs["BugcheckCode"]="0";
        Ok(TraceDe(k)==null,"redémarrage sans preuve");
        k.Champs["BugcheckCode"]="278";
        Ok(TraceDe(k).Source.EndsWith("116"),"BSOD 116");
        var z=Wer("119");z.Champs["EventName"]="BlueScreen";
        Ok(TraceDe(z).Eligible,"119");
        var a=new Evenement{Fournisseur="Application Error",Journal="Application",Date=t,Numero=1000};
        a.Champs["AppName"]=@"Z:\Exemples\anonyme\jeu.exe";
        a.Champs["ModuleName"]="kernelbase.dll";
        Ok(TraceDe(a)==null,"crash sans AMD");
        a.Champs["ModuleName"]="amdxc64.dll";
        a.Champs["ExceptionCode"]="c0000005";
        Ok(TraceDe(a).Application=="jeu.exe" && TraceDe(a).Exception=="0xC0000005","module et exception");
        var r=Registre.Neuf(t.AddSeconds(-1),true);
        var b=Wer("141");
        b.Champs["AttachedFiles"]=@"C:\Windows\LiveKernelReports\WATCHDOG-"+t.AddDays(-12).ToLocalTime().ToString("yyyyMMdd-HHmm")+".dmp";
        r.Integrer(new[]{TraceDe(b),x,TraceDe(d),TraceDe(a)},m,t.AddSeconds(5));
        Ok(r.Rapports.Count==2 && r.Rapports.Count(j=>j.Etat==Statut.Historique)==1,"réédition WER et signaux complémentaires");
        var brouillon=r.Rapports[0].Composer().ToString();
        Ok(brouillon.Contains("jeu.exe") && !brouillon.Contains("anonyme") && !brouillon.Contains(@":\") && !brouillon.Contains("dmp"),"minimisation");
        w.Date=t.AddHours(4);
        Ok(r.Integrer(new[]{TraceDe(w)},m,t.AddHours(4))==0,"même identifiant WER quatre heures après");
        Ok(r.Suivant(t.AddSeconds(20))==null,"regroupement");
        var cible=r.Suivant(t.AddMinutes(1));
        Ok(cible!=null,"planification");
        r.Marquer(cible,t.AddMinutes(1));
        Ok(r.Suivant(t.AddMinutes(3))==null,"pas de double envoi");
        var c=Wer("141");c.Date=t.AddSeconds(20);
        r.Integrer(new[]{TraceDe(c)},m,t.AddSeconds(40));
        Ok(r.Rapports.Count==3,"deux crashs rapprochés");
        var dir=Path.Combine(Path.GetTempPath(),"Sentinelle-Test-"+Guid.NewGuid().ToString("N"));
        var stockage=new Stockage(dir);
        try {
            var premierLancement=stockage.ChargerOuCreer(t.AddSeconds(-1));
            Ok(!premierLancement.Automatique,"premier lancement en suivi local");
            Ok(premierLancement.BarreDesTaches,"bouton de fenêtre proposé au premier lancement");
            premierLancement.BarreDesTaches=false;
            premierLancement.Integrer(new[]{TraceDe(Wer("141"))},m,t);
            Ok(premierLancement.Rapports.Single().Etat==Statut.Local && premierLancement.Suivant(t.AddHours(1))==null,
                "aucun envoi par défaut, même en cas d’incident éligible");
            premierLancement.Basculer(true,t.AddMinutes(2));
            stockage.Sauver(premierLancement);
            var choix=stockage.ChargerOuCreer(t.AddMinutes(3));
            Ok(!choix.BarreDesTaches,"choix de la barre des tâches mémorisé");
            Ok(choix.Automatique && choix.Suivant(t.AddMinutes(4))==null,"accord conservé sans rattrapage des incidents antérieurs");
            choix.Basculer(false,t.AddMinutes(5));
            stockage.Sauver(choix);
            Ok(!stockage.ChargerOuCreer(t.AddMinutes(6)).Automatique,"désactivation conservée au redémarrage");
            stockage.Sauver(r);
            stockage.Sauver(r);
            r=stockage.Charger();
            Ok(r.Rapports.Count==3 && r.Suivant(t.AddHours(2)).Id!=cible.Id && r.Integrer(new[]{x},m,t)==0,"reprise atomique");
        } finally {if(File.Exists(stockage.Fichier))File.Delete(stockage.Fichier); if(Directory.Exists(dir))Directory.Delete(dir);}
        r.Basculer(false,t.AddHours(2));
        Ok(r.Suivant(t.AddHours(3))==null && r.Rapports.All(j=>j.Etat!=Statut.EnAttente),"désactivation");
        r.Basculer(true,t.AddHours(4));
        Ok(r.Suivant(t.AddHours(5))==null,"aucun rattrapage après désactivation");
        Ok(Transmission.Interpreter("Votre rapport de bug a été envoyé avec succès.")==Statut.Confirme,"confirmation AMD");
        Ok(Transmission.Interpreter("Impossible d’envoyer votre rapport.")==Statut.Echec,"refus de transmission");
        Ok(Transmission.Interpreter("Envoi du rapport en cours") == Statut.Demande,"aucune confirmation inventée");
        Ok(!OutilAmd.Signe(typeof(AutoTests).Assembly.Location),"refus d’un binaire non signé");
        Ok(Contexte.Jeu(@"C:\Applications\Browser\browser.exe")=="" && Contexte.Jeu(@"D:\Games\steamapps\common\Jeu\CrashReporter.exe")=="","rejet d’une application courante ou d’un assistant de diagnostic");
        Ok(Contexte.Jeu(@"D:\Steam\steamapps\common\Partie\bin\jeu.exe")=="jeu.exe","contexte du jeu sans chemin");
        var correction=Wer("141");
        var sample=TraceDe(correction);
        sample.Jeu="jeu.exe";
        var rapport=new Rapport();
        rapport.Ajouter(sample);
        Ok(rapport.Composer().Jeu=="jeu.exe" && rapport.Composer().Etapes.Contains(Langue.T("unclear")),"attribution prudente du jeu");
        var attente=Registre.Neuf(t.AddSeconds(-1),true);
        attente.Integrer(new[]{sample},m,t);
        for(int i=0;i<4;i++) attente.Reporter(attente.Rapports[0],t,"Remplissage impossible.",true);
        Ok(attente.Rapports[0].Etat==Statut.AVerifier && attente.Suivant(t.AddDays(1))==null,"arrêt des essais");
        Ok(!TraceDe(Wer("141","00000000-0000-0000-0000-000000000000")).Eligible,"identifiant nul");
        Ok(Transmission.Interpreter("Votre rapport de problème n’a pas encore été envoyé à AMD.")==Statut.Echec,"refus de la confirmation négative");
        var dxg=TraceDe(Wer("193"));
        Ok(dxg!=null&&!dxg.Eligible&&dxg.Famille=="dxg","0x193 reste local");
        var mixte=Registre.Neuf(t.AddSeconds(-1),true);
        mixte.Integrer(new[]{dxg,TraceDe(Wer("141"))},m,t);
        Ok(mixte.Rapports.Count==2 && mixte.Suivant(t.AddMinutes(2)).Sources.SequenceEqual(new[]{"LiveKernelEvent 0x141"}),"0x193 séparé d’un incident simultané");
        var hdr=new Evenement{Date=t,Journal="System",Fournisseur="Display",Numero=4123,Donnees="HDR"};
        Ok(TraceDe(hdr)==null,"notification de disponibilité HDR sans envoi");
        var panneau=Registre.Neuf(t.AddDays(1),true);
        var instants=new[]{0,60,900,960,10200};
        foreach(var decalage in instants){var e=Wer("141");e.Date=t.AddSeconds(decalage);panneau.Integrer(new[]{TraceDe(e)},m,t.AddDays(1));}
        Ok(panneau.Rapports.Count==5 && ReperesLocaux.Periodes(panneau.Rapports)==3,"trois périodes pour cinq délais");
        var ecran=new Rapport{Quand=t};ecran.Ajouter(TraceDe(Wer("1a8")));
        var index=new ReperesLocaux(); index.Hdr.Add(t.AddSeconds(44));index.Redemarrages.Add(t.AddSeconds(150));
        Ok(index.Contexte(ecran,panneau.Rapports).Contains("HDR") && index.Contexte(ecran,panneau.Rapports).Contains(Langue.T("restart")),"contexte écran noir");
        Ok(!ecran.Composer().ToString().Contains("HDR")&&!ecran.Eligible,"contexte sans modification du rapport");
        index.Hdr.Clear();index.Hdr.Add(t.AddMinutes(2));
        Ok(!index.Contexte(ecran,panneau.Rapports).Contains("HDR"),"aucune fausse proximité HDR");
        var ancien=panneau.Rapports[0];
        index.LireSuivi(panneau.Rapports.Select(y=>y.Id+"   heure   source").Concat(new[]{"Réception non confirmée."}));
        Ok(index.Groupe(ancien) && index.Etat(ancien)==Statut.Demande && index.Nombre(ancien)==5,"envoi groupé non confirmé");
        Ok(ancien.Etat==Statut.Historique && panneau.Suivant(t.AddDays(1))==null,"affichage sans nouvelle tentative");
        index.LireSuivi(new[]{ancien.Id+"   heure   source","Le formulaire AMD a confirmé l’envoi du rapport groupé."});
        Ok(index.Etat(ancien)==Statut.Confirme && !index.Groupe(ecran),"confirmation explicite liée à la bonne fiche");
        var suivi=new[]{ancien.Id+"   heure   source","Réception non confirmée.","AMD indique que le rapport groupé n’a pas encore été envoyé. Renvoi automatique bloqué."};
        index.LireSuivi(suivi);
        Ok(index.Etat(ancien)==Statut.AVerifier,"statut du lot non envoyé");
        index.LireSuivi(new[]{panneau.Rapports[1].Id+"   heure   source"}.Concat(suivi));
        var individuel=new Rapport{Id=ancien.Id,Etat=Statut.Confirme,Tentative=t};
        Ok(!index.Groupe(individuel) && index.Etat(individuel)==Statut.Confirme &&
            index.Etat(panneau.Rapports[1])==Statut.AVerifier,"confirmation individuelle distincte du lot");
        index.LireSuivi(suivi.Concat(new[]{"Réception non confirmée."}));
        Ok(index.Etat(ancien)==Statut.Demande,"aucune réutilisation d’un ancien statut de lot");
        index.LireSuivi(suivi.Concat(new[]{"Le formulaire AMD a confirmé l’envoi du rapport groupé."}));
        Ok(index.Etat(ancien)==Statut.Confirme,"résultat du lot le plus récent");
        foreach(var texte in new[]{"Your bug report has been successfully submitted.","Votre rapport a bien été envoyé à AMD.","Nous avons bien reçu votre rapport.","Your report was sent to AMD.","Rapport envoyé avec succès."})
            Ok(Transmission.Interpreter(texte)==Statut.Confirme,"succès explicite");
        foreach(var texte in new[]{"Merci.","Envoyer le rapport","Your report has not yet been sent to AMD.","Not successfully submitted your report","Une fois que votre rapport a été envoyé à AMD, quittez.","Votre rapport a été envoyé à AMD ?","Réception non confirmée","Fermer","Rapport non envoyé","Envoi du rapport en cours","",null})
            Ok(Transmission.Interpreter(texte)!=Statut.Confirme,"absence de confirmation");
        Ok(Accuse.Classer("Votre rapport de problème n’a pas encore été envoyé à AMD.\r\nVoulez-vous quitter ?")==Retour.NonEnvoye,"dialogue de sortie");
        Ok(Accuse.Classer("Impossible d’envoyer votre rapport. Rapport envoyé avec succès.")==Retour.Refuse,"refus prioritaire");
        Ok(Accuse.Etat(Retour.Ferme)==Statut.Demande,"une fermeture ne confirme rien");
        var sansReponse=new Rapport{Tentative=t,CodeNote="prepare"};
        Accuse.Consigner(sansReponse,Retour.BrouillonOuvert);
        Ok(sansReponse.Etat==Statut.Demande && !sansReponse.PeutPreRemplir && Langue.Bilan(sansReponse)==Langue.T("draftOpen"),"brouillon ouvert, bloqué et non confirmé");
        Accuse.Consigner(sansReponse,Retour.NonEnvoye);
        Ok(sansReponse.Etat==Statut.Echec && sansReponse.Tentative==t && Langue.Bilan(sansReponse)==Langue.T("notSent"),"non-envoi explicite sans effacer le verrou");
        Accuse.Consigner(sansReponse,Retour.Reussi);
        Ok(sansReponse.Etat==Statut.Confirme && Langue.Bilan(sansReponse)==Langue.T("confirmedNote"),"accusé explicite remplace la préparation");
        Ok(Accuse.Classer("Votre rapport a été envoyé. Merci pour votre aide !")==Retour.Reussi,"confirmation explicite sans mention de la destination");
        Ok(Accuse.Classer("No report successfully submitted.")!=Retour.Reussi,"pas de faux succès anglais");
        Ok(Accuse.Classer("Ce champs est obligatoire.")==Retour.Saisie,"libellé tel qu’affiché par AMD");
        Ok(Accuse.Classer("Envoi de votre rapport de bug.")==Retour.Traitement,"titre de progression AMD");
        Ok(Accuse.Classer("Récupération des informations sur le système.")==Retour.Traitement,"collecte ne vaut pas réception");
        Ok(Accuse.Classer("Veuillez vérifier votre connexion internet et réessayer.")==Retour.Refuse,"erreur réseau explicite");
        Ok(Accuse.Classer("Merci d’avoir envoyé votre rapport de bug.")==Retour.Reussi,"fin d’envoi AMD");
        Ok(Accuse.Classer("Les détails de votre problème ont été transmis à AMD pour être étudiés.")==Retour.Reussi,"transmission AMD");
        Ok(Accuse.Classer("Merci d’avoir envoyé votre rapport de bug ?")!=Retour.Reussi,"pas de confirmation interrogative");
        Ok(Accuse.Classer("Votre dernier rapport n’a pas été envoyé correctement. Voulez-vous essayer de l’envoyer à nouveau ?")==Retour.NonEnvoye,"aucun renvoi depuis un ancien échec");
        var reg=Registre.Neuf(t.AddSeconds(-1),true);
        var original=Wer("141");
        var copie=Wer("141");
        var autreDump=Wer("141");
        string horodatage=t.ToLocalTime().ToString("yyyyMMdd-HHmm");
        string racine=@"C:\Windows\LiveKernelReports\WATCHDOG-"+horodatage;
        original.Champs["AttachedFiles"]=racine+".dmp";
        copie.Champs["AttachedFiles"]=racine.ToLowerInvariant()+".DMP";
        autreDump.Champs["AttachedFiles"]=racine+"-1.dmp";
        reg.Integrer(new[]{TraceDe(original),TraceDe(copie),TraceDe(autreDump)},m,t);
        Ok(reg.Rapports.Count==2,"deux identifiants pour le même fichier et suffixe distinct");
        Ok(!reg.Rapports.SelectMany(j=>j.Signaux).Any(s=>s.Contains(@":\")),"aucun chemin dans la clé");
        var tardif=Registre.Neuf(t.AddSeconds(-1),true);
        var initial=Wer("141",original.Champ("ReportId"));
        tardif.Integrer(new[]{TraceDe(initial)},m,t);
        tardif.Integrer(new[]{TraceDe(copie),TraceDe(original)},m,t);
        Ok(tardif.Rapports.Count==1,"alias tardif appris avant une nouvelle publication");
        var ensemble=Registre.Neuf(t.AddSeconds(-1),true);
        ensemble.Integrer(new[]{TraceDe(initial),TraceDe(copie),TraceDe(original)},m,t);
        Ok(ensemble.Rapports.Count==1 && ensemble.Rapports[0].Signaux.Count==3,"file WER, réédition et événement original dans le désordre");
        var sansId=Wer("141","");sansId.Champs["AttachedFiles"]=racine+".dmp";
        ensemble.Integrer(new[]{TraceDe(sansId)},m,t);
        Ok(ensemble.Rapports.Count==1,"le même fichier sans identifiant reste un seul rapport");
        var dossier=Path.Combine(Path.GetTempPath(),"Sentinelle-Verrou-"+Guid.NewGuid().ToString("N"));
        var disque=new Stockage(dossier);
        try {
            var fiche=reg.Rapports[0];
            disque.Sauver(reg);
            disque.Reserver(fiche);
            var restauration=disque.Charger();
            Ok(disque.DejaTente(restauration.Rapports[0]) && !disque.DejaTente(restauration.Rapports[1]),"restauration du XML avant le clic");
            var nouvelle=new Rapport();nouvelle.Ajouter(TraceDe(copie));
            bool refuse=false;
            try{disque.Reserver(nouvelle);}catch(DejaReserve){refuse=true;}
            Ok(refuse,"même incident sous un autre identifiant bloqué après redémarrage");
            foreach(string nom in disque.Marqueurs(fiche))File.Delete(nom);
        } finally {
            if(File.Exists(disque.Fichier))File.Delete(disque.Fichier);
            if(Directory.Exists(Path.Combine(dossier,"tentatives")))Directory.Delete(Path.Combine(dossier,"tentatives"));
            if(Directory.Exists(dossier))Directory.Delete(dossier);
        }
        // The second event must survive, even inside the 75 second correlation window.
        var svc=new Evenement{Date=t.AddSeconds(25),Journal="System",Numero=7031,Fournisseur="Service Control Manager"};
        svc.Champs["param1"]="AMD Crash Defender Service";
        var pause=Registre.Neuf(t.AddSeconds(-1),true);
        pause.Integrer(new[]{TraceDe(Wer("141"))},m,t);
        pause.Suspendre(true,t.AddSeconds(2));
        pause.Suspendre(false,t.AddSeconds(20));
        pause.Integrer(new[]{TraceDe(svc)},m,svc.Date);
        Ok(pause.Suivant(t.AddSeconds(70))?.Quand==svc.Date && pause.Rapports.Count==2,"isoler les reprises proches");
        var fin=Registre.Neuf(t.AddSeconds(-1),true);
        fin.Integrer(new[]{TraceDe(Wer("141"))},m,t);
        fin.Marquer(fin.Suivant(t.AddSeconds(36)),t.AddSeconds(36));
        svc.Date=t.AddSeconds(50);
        fin.Integrer(new[]{TraceDe(svc)},m,svc.Date);
        Ok(fin.Rapports.Any(j=>j.Signaux.Contains(TraceDe(svc).Cle) && j.Etat==Statut.Local)
            && fin.Suivant(t.AddMinutes(5))==null,"complément local après tentative");
        Ok(!fin.Rapports.Any(j=>j.PeutPreRemplir),"un signal tardif ne permet pas de recréer le brouillon");
        var piloteTest=new Rapport{Carte="GPU",Pilote=""};
        var configuration=new Machine{Radeon=true,Carte="GPU",Pilote=""};
        Ok(!piloteTest.PiloteVerifie(configuration),"deux versions vides ne confirment pas le pilote");
        configuration.Pilote=piloteTest.Pilote="1.0";
        Ok(piloteTest.PiloteVerifie(configuration),"carte et version concordantes");
        configuration.Radeon=false;
        Ok(!piloteTest.PiloteVerifie(configuration),"pas de pilote Radeon actif");
        configuration.Radeon=true;
        configuration.Carte=piloteTest.Carte="";
        Ok(!piloteTest.PiloteVerifie(configuration),"deux noms de cartes vides ne suffisent pas");
        var stop=Registre.Neuf(t.AddSeconds(-1),true);
        var stop2=Wer("119");stop2.Date=t.AddMinutes(5);stop2.Champs["EventName"]="BlueScreen";
        stop2.Champs["AttachedFiles"]=z.Champs["AttachedFiles"]=@"Z:\Samples\051524-12345-01.dmp";
        stop.Integrer(new[]{TraceDe(z),TraceDe(stop2)},m,stop2.Date);
        Ok(stop.Rapports.Count==1,"réédition du même minidump");
        stop2.Champs["ReportId"]=Guid.NewGuid().ToString();
        stop2.Champs["AttachedFiles"]=@"Z:\Samples\051524-12345-02.dmp";
        stop.Integrer(new[]{TraceDe(stop2)},m,stop2.Date);
        Ok(stop.Rapports.Count==2,"arrêts distincts du même code");
        var differe=Registre.Neuf(t.AddSeconds(75),true);
        var arrive=Wer("141");arrive.Date=t.AddMinutes(2);
        differe.Integrer(new[]{TraceDe(arrive)},m,arrive.Date);
        arrive.Champs["AttachedFiles"]=racine+".dmp";
        differe.Integrer(new[]{TraceDe(arrive)},m,arrive.Date);
        Ok(differe.Suivant(t.AddMinutes(3))==null,"preuve ancienne arrivée après la mise en file");
        var tard=Registre.Neuf(t.AddSeconds(-1),true);
        tard.Suspendre(true,t.AddSeconds(5));
        tard.Suspendre(false,t.AddSeconds(80));
        var annuaire=Wer("141",arrive.Champ("ReportId"));annuaire.Date=t.AddSeconds(125);
        tard.Integrer(new[]{TraceDe(annuaire)},m,annuaire.Date);
        tard.Integrer(new[]{TraceDe(arrive)},m,annuaire.Date);
        Ok(tard.Suivant(t.AddMinutes(3))==null,"preuve antérieure à la reprise");
        var pression=Registre.Neuf(t.AddSeconds(-1),true);
        pression.Integrer(Enumerable.Range(0,201).Select(i=>TraceDe(Wer("141"))),m,t);
        Ok(pression.Rapports.Count==201,"aucune éviction en attente");
        foreach(var texte in new[]{"Your report was sent to AMD but rejected.","To have your report sent to AMD, press Send."})
            Ok(Transmission.Interpreter(texte)!=Statut.Confirme,"consigne ou refus");
        a.Champs["AppName"]="RadeonSoftware.exe";a.Champs["ModuleName"]="nvwgf2umx.dll";
        Ok(!TraceDe(a).Eligible,"pilote concurrent");
        var bac=Path.Combine(Path.GetTempPath(),"AMD-Test-"+Guid.NewGuid().ToString("N"));
        var profil=new Stockage(bac);
        try {
            var actif=Registre.Neuf(t,true);
            actif.Integrer(new[]{TraceDe(Wer("141"))},m,t);
            profil.Sauver(actif);
            File.WriteAllText(profil.Fichier,File.ReadAllText(profil.Fichier).Replace("<VersionFile>1</VersionFile>",""));
            var migration=profil.Charger();
            Ok(migration.Automatique && migration.Rapports.Single().Etat==Statut.Local &&
                migration.Suivant(t.AddMinutes(2))==null,"migration de la file 1.5.1");
            migration.Integrer(new[]{TraceDe(svc)},m,svc.Date);
            Ok(migration.Suivant(t.AddMinutes(3))?.Quand==svc.Date,"les nouvelles fiches restent distinctes");
            actif.Basculer(false,t.AddMinutes(1));
            using(var bloque=new FileStream(profil.Fichier+".tmp",FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                try{profil.Sauver(actif);}catch(IOException){}
            }
            Ok(!profil.Charger().Automatique && profil.Charger().SuiviSuspendu,"révocation interrompue");
            profil.Sauver(actif);
            File.WriteAllText(profil.Fichier,"<Sentinelle>");
            var repare=profil.ChargerOuCreer(t);
            Ok(!repare.Automatique && repare.SuiviSuspendu && Directory.GetFiles(bac,"*.bak").Length==1,"sauvegarde du profil illisible");
        } finally {
            foreach(var fichier in Directory.GetFiles(bac))File.Delete(fichier);
            Directory.Delete(bac);
        }
        var choixFr=new[]{"Autre","Erreur d’installation / de désinstallation","Crash / Suspension / Écran bleu",
            "Fonctionnalité du logiciel incorrecte","Le jeu ne se charge pas / Erreur d’application"};
        var choixEn=new[]{"Other","Installation / Uninstallation Error","Crash / Hang / Blue screen",
            "Incorrect Software Functionality","Game Fails to Launch / Application Error"};
        foreach(var cas in new[]{
            ("video","LiveKernelEvent 0x141",Modele.Delai,2),("video","Display 4101",Modele.Recuperation,2),
            ("arret","BlueScreen 0x116",Modele.Arret,2),("app","Application Hang 1002",Modele.Blocage,2),
            ("app","WER APPCRASH",Modele.Application,4),("amd","Service Control Manager 7031",Modele.Service,3),
            ("ecran","LiveKernelEvent 0x1A8",Modele.Ecran,2),("installation","Kernel-PnP 411",Modele.Installation,1),
            ("dxg","LiveKernelEvent 0x193",Modele.Diagnostic,0)}){
            var incident=new Rapport{Quand=t,Etat=Statut.Historique,Familles={cas.Item1},Sources={cas.Item2}};
            var fiche=incident.Composer();
            Ok(incident.PeutPreRemplir && fiche.Modele==cas.Item3 && fiche.Description.Contains(cas.Item2) &&
                fiche.Etapes.Contains(Langue.T("unknownApp")),"modèle "+cas.Item3);
            foreach(var options in new[]{choixFr,choixEn})Ok(Champs.ChoisirSymptome(fiche.Modele,options)==cas.Item4,"libellé "+cas.Item3);
            incident.Tentative=t;
            Ok(!incident.PeutPreRemplir,"pas de nouvelle tentative "+cas.Item3);
        }
        foreach(var invalides in new[]{new[]{"Crash / A","Crash / B"},new[]{"Unknown"}}){
            bool rejet=false;
            try{Champs.ChoisirSymptome(Modele.Arret,invalides);}catch(InvalidOperationException){rejet=true;}
            Ok(rejet,"libellé ambigu ou manquant");
        }
        BancConfirmation.Executer(Ok);
        Console.WriteLine("OK • "+nb+" contrôles locaux réussis");
    }
}
