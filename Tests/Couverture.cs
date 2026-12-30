// AMD Bug Reporter+ | Diffusion gratuite, revente interdite. Voir LICENSE.
using System;
using System.Collections.Generic;
using System.Linq;
using AmdBugReporter;

internal static class Couverture
{
    internal static void Verifier(Action<bool,string> ok)
    {
        var t=new DateTime(2024,5,15,12,0,0,DateTimeKind.Utc);
        var amd=new Machine{Radeon=true,UniquementAmd=true};
        var multiple=new Machine{Radeon=true};
        var autre=new Machine();
        var echecs=new List<string>();
        int total=0;
        void Cas(bool valide,string titre){total++;if(!valide)echecs.Add(titre);}
        Evenement Wer(string code,string fichiers="",string type="LiveKernelEvent"){
            var e=new Evenement{Date=t,Journal="Application",Numero=1001,Fournisseur="Windows Error Reporting"};
            e.Champs["EventName"]=type;
            e.Champs["ReportId"]=Guid.NewGuid().ToString();
            e.Champs["P1"]=code;
            e.Champs["AttachedFiles"]=fichiers;
            return e;
        }
        foreach(string code in new[]{"117","141","142","187","1B0"}){
            Cas(Detection.Identifier(Wer(code),amd)?.Eligible==true,"vidéo "+code);
            Cas(Detection.Identifier(Wer(code,"nvlddmkm.sys"),amd)==null,"autre pilote "+code);
            Cas(Detection.Identifier(Wer(code),autre)==null,"hors AMD "+code);
            Cas(Detection.Identifier(Wer(code,"amdkmdag.sys"),multiple)?.Eligible==true,"pilote explicite "+code);
            Cas(Detection.Identifier(Wer(code),multiple)==null,"mixte non attribuable "+code);
        }
        foreach(string code in new[]{"193","1A8","1B8","21C8"})
            Cas(Detection.Identifier(Wer(code),amd)?.Eligible==false,"diagnostic local "+code);
        foreach(string code in new[]{"B4","10E","113","116","119","187"}){
            Cas(Detection.Identifier(Wer("0x000"+code,"","BlueScreen"),amd)?.Eligible==true,"arrêt "+code);
            Cas(Detection.Identifier(Wer(code,"igdkmd64.sys","BlueScreen"),amd)==null,"arrêt Intel "+code);
        }
        foreach(string code in new[]{"124","9F","133","EA","144","101","0"})
            Cas(Detection.Identifier(Wer(code,"","BlueScreen"),amd)==null,"arrêt générique "+code);
        Cas(Detection.Identifier(Wer("EA","amdkmdag.sys","BlueScreen"),multiple)?.Eligible==true,"pilote bloqué AMD");
        Cas(Detection.Identifier(Wer("FF01","amdkmdag.sys"),amd)?.Eligible==false,"diagnostic AMD non répertorié local");
        Cas(Detection.Identifier(Wer("FF01"),amd)==null,"code inconnu générique");
        var app=Wer("Exemple.exe","","APPCRASH");
        app.Champs["P4"]="amdvlk64.dll";app.Champs["P7"]="c0000005";
        Cas(Detection.Identifier(app,amd)?.Exception=="0xC0000005","module Vulkan WER");
        app.Champs["P4"]="kernelbase.dll";
        Cas(Detection.Identifier(app,amd)==null,"application sans lien AMD");
        app.Champs["P4"]="amdgpuNotes.dll";
        Cas(Detection.Identifier(app,amd)==null,"nom de module trompeur");
        Cas(Detection.Identifier(Wer("RadeonSoftware.exe","","AppHangB1"),amd)?.Eligible==true,"blocage Adrenalin WER");
        var install=new Evenement{Journal="Application",Date=t,Fournisseur="MsiInstaller",Numero=11708,Donnees="AMD Chipset Software"};
        Cas(Detection.Identifier(install,amd)?.Famille=="chipset","installation chipset");
        install.Donnees="Other Software";
        Cas(Detection.Identifier(install,amd)==null,"installation non AMD");
        var d=new Evenement{Journal="System",Date=t,Fournisseur="Display",Numero=4101,Donnees="Autre"};
        Cas(Detection.Identifier(d,amd)==null,"pilote non identifié");
        d.Donnees="amduw23g";
        Cas(Detection.Identifier(d,multiple)?.Eligible==true,"pilote Radeon sur PC mixte");
        var anterieur=Registre.Neuf(t.AddSeconds(-5),false);
        anterieur.Integrer(new[]{Detection.Identifier(Wer("141"),amd)},amd,t);
        anterieur.Basculer(true,t.AddSeconds(1));d.Date=t.AddSeconds(2);
        anterieur.Integrer(new[]{Detection.Identifier(d,amd)},amd,t.AddSeconds(2));
        Cas(anterieur.Suivant(t.AddMinutes(2))?.Quand==d.Date,"frontière du consentement");
        var groupe=Registre.Neuf(t.AddSeconds(-1),true);
        groupe.Integrer(new[]{Detection.Identifier(Wer("1a8"),amd),Detection.Identifier(Wer("141"),amd)},amd,t);
        Cas(groupe.Suivant(t.AddMinutes(1))?.Sources.Count==1,"diagnostic local exclu du rapport");
        Cas(Accuse.Classer("Your previous report was sent to AMD.")!=Retour.Reussi,"ancien accusé");
        Cas(Accuse.Classer("Report sent to AMD yesterday.")!=Retour.Reussi,"message rétrospectif");
        var cpu=new Machine{ProcesseurAmd=true};
        var whea=new Evenement{Date=t,Journal="System",Fournisseur="Microsoft-Windows-WHEA-Logger",Numero=18};
        foreach(var n in new[]{18,19}){
            whea.Numero=n;
            whea.Champs["ErrorSource"]=n==18?"3":"1";
            whea.Champs["ApicId"]="0";
            Cas(Detection.Identifier(whea,cpu) is {Eligible:false,Famille:"processeur"},"WHEA processeur AMD "+n);
            Cas(Detection.Identifier(whea,amd)==null,"WHEA CPU non AMD "+n);
            whea.Champs.Remove("ApicId");
            Cas(Detection.Identifier(whea,cpu)==null,"WHEA non attribué "+n);
        }
        whea.Numero=17;
        whea.Champs["PrimaryDeviceName"]=@"PCI\VEN_8086&DEV_0000";
        Cas(Detection.Identifier(whea,cpu)==null,"PCIe autre constructeur");
        whea.Champs["PrimaryDeviceName"]=@"PCI\VEN_1022&DEV_0000";
        Cas(Detection.Identifier(whea,cpu) is {Eligible:false,Famille:"materiel"},"PCIe AMD explicite");
        var pnp=new Evenement{Date=t,Journal="Microsoft-Windows-Kernel-PnP/Configuration",Fournisseur="Microsoft-Windows-Kernel-PnP",Numero=411};
        pnp.Champs["ClassGuid"]="{4d36e968-e325-11ce-bfc1-08002be10318}";
        pnp.Champs["DeviceInstanceId"]=@"PCI\VEN_10DE&DEV_0000";
        Cas(Detection.Identifier(pnp,amd)==null,"installation d’une autre marque");
        pnp.Champs["DeviceInstanceId"]=@"PCI\VEN_1002&DEV_0000\EXEMPLE";
        var panne=Detection.Identifier(pnp,autre);
        Cas(panne is {Eligible:false,Famille:"installation"},"installation AMD même sans pilote actif");
        var fiche=new Rapport();fiche.Ajouter(panne);
        Cas(!fiche.Composer().ToString().Contains("EXEMPLE"),"identifiant matériel exclu");
        pnp.Champs["ClassGuid"]="inconnu";
        Cas(Detection.Identifier(pnp,amd)==null,"classe non vidéo");
        foreach(string appCpu in new[]{"AMDRyzenMaster.exe","AMD Ryzen Master.exe","AMDRyzenMasterSDK.exe"})
            Cas(Detection.Identifier(Wer(appCpu,"","APPCRASH"),cpu) is {Eligible:false,Famille:"ryzen"},"processus Ryzen Master "+appCpu);
        var service=new Evenement{Date=t,Journal="System",Fournisseur="Service Control Manager",Numero=7000};
        foreach(var n in new[]{7000,7001,7023,7024,7031,7034}){
            service.Numero=n;
            service.Champs["param1"]="AMD Crash Defender Service";
            Cas(Detection.Identifier(service,amd)?.Eligible==true,"service graphique "+n);
            service.Champs["param1"]="AMD Ryzen Master SDK Service";
            Cas(Detection.Identifier(service,cpu) is {Eligible:false,Famille:"ryzen"},"service CPU "+n);
            service.Champs["param1"]="amdgpio2";
            Cas(Detection.Identifier(service,cpu) is {Eligible:false,Famille:"chipset"},"service chipset "+n);
            service.Champs["param1"]="Windows Update";
            Cas(Detection.Identifier(service,amd)==null,"autre service "+n);
        }
        foreach(var module in new[]{"amdvlk64.dll","atio6axx.dll","atidxx64.dll","amdxc64.dll","aticfx64.dll","amdhip64.dll","amdocl64.dll"}){
            app.Champs["P4"]=module;
            Cas(Detection.Identifier(app,amd)?.Eligible==true,"module "+module);
        }
        service.Champs["param1"]="amdpsp";
        var separes=Registre.Neuf(t.AddSeconds(-1),true);
        separes.Integrer(new[]{Detection.Identifier(service,cpu),Detection.Identifier(Wer("117"),amd)},amd,t);
        var automatique=separes.Suivant(t.AddMinutes(2));
        Cas(separes.Rapports.Count==2 && automatique!=null && automatique.Sources.Count==1 && !automatique.Composer().ToString().Contains("chipset"),"aucune fusion chipset et GPU");
        Cas(Detection.Identifier(Wer("AMDSoftwareInstaller.exe","","APPCRASH"),cpu)?.Famille=="installation","installation identifiée");
        Cas(Detection.Identifier(Wer("setup.exe","","APPCRASH"),cpu)==null,"installation non identifiée");
        Cas(!separes.PeutConfier(automatique),"refus sans réservation");
        separes.Marquer(automatique,t.AddMinutes(2));
        Cas(separes.PeutConfier(automatique),"préparation autorisée");
        separes.Basculer(false,t.AddMinutes(3));
        Cas(!separes.PeutConfier(automatique),"retrait du consentement avant le clic");
        separes.Basculer(true,t.AddMinutes(4));
        Cas(!separes.PeutConfier(automatique),"aucune ancienne réservation après réactivation");
        if(echecs.Count>0)throw new Exception(echecs.Count+" échecs sur "+total+" cas • "+string.Join(", ",echecs));
        for(int i=0;i<total;i++)ok(true,"couverture AMD");
    }
}
