// AMD Bug Reporter+ | Diffusion gratuite, revente interdite. Voir LICENSE.
using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.Win32;

namespace AmdBugReporter
{
    internal sealed class Machine
    {
        public string Carte="", Pilote="", Windows="";
        public bool Radeon, UniquementAmd, ProcesseurAmd;

        public static Machine Lire()
        {
            var m=new Machine();
            using(var cpu=Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0"))
                m.ProcesseurAmd=string.Equals(cpu?.GetValue("VendorIdentifier") as string,"AuthenticAMD",StringComparison.OrdinalIgnoreCase);
            using(var w=Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
            {
                string build=Convert.ToString(w?.GetValue("CurrentBuild"));
                m.Windows=(int.TryParse(build,out int b)&&b>=22000?"Windows 11":"Windows 10")+" "+w?.GetValue("DisplayVersion")+" ("+build+"."+w?.GetValue("UBR")+")";
            }
            using var recherche=new ManagementObjectSearcher("SELECT Name, DriverVersion, ConfigManagerErrorCode, PNPDeviceID, CurrentHorizontalResolution FROM Win32_VideoController");
            recherche.Options.Timeout=TimeSpan.FromSeconds(10);
            using var cartes=recherche.Get();
            int autres=0;
            foreach(ManagementObject c in cartes)
            using(c)
            {
                string pci=Convert.ToString(c["PNPDeviceID"])??"";
                if(Convert.ToInt32(c["ConfigManagerErrorCode"])!=0){
                    if(Regex.IsMatch(pci,@"^PCI\\VEN_(10DE|8086)&",RegexOptions.IgnoreCase))autres++;
                    continue;
                }
                if(pci.IndexOf("VEN_1002",StringComparison.OrdinalIgnoreCase)<0){autres++; continue;}
                m.Radeon=true;
                if(m.Carte=="" || c["CurrentHorizontalResolution"]!=null)
                {
                    m.Carte=Convert.ToString(c["Name"]);
                    m.Pilote=Convert.ToString(c["DriverVersion"]);
                }
            }
            m.UniquementAmd=m.Radeon && autres==0;
            return m;
        }
    }

    internal sealed class Trace
    {
        public string Cle, Source, Raison, Application="", Module="", Exception="", Famille, Jeu="", Alias="";
        public DateTime Quand;
        public bool Eligible;
        public int Priorite;
    }

    internal sealed class Evenement
    {
        public string Journal, Fournisseur, Donnees;
        public int Numero;
        public long Ligne;
        public DateTime Date;
        public Dictionary<string,string> Champs=new(StringComparer.OrdinalIgnoreCase);
        public string Champ(string cle)=>Champs.TryGetValue(cle,out var v)?v??"":"";
        public static Evenement Lire(EventRecord e)
        {
            var r=new Evenement{Journal=e.LogName,Fournisseur=e.ProviderName,Numero=e.Id,
                Ligne=e.RecordId??0,Date=e.TimeCreated.Value.ToUniversalTime()};
            var xml=XElement.Parse(e.ToXml());
            var d=xml.Element(xml.Name.Namespace+"EventData");
            if(d!=null) foreach(var v in d.Elements()) r.Champs[(string)v.Attribute("Name")??r.Champs.Count.ToString()]=v.Value;
            r.Donnees=string.Join(" ",r.Champs.Values);
            return r;
        }
    }

    internal static class Detection
    {
        const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
        static readonly Regex ModuleAmd=new(@"^(?:atio6axx|atioglxx|(?:ati(?:dxx|cfx|ogl|umdag|umdva|dcm|dx|egl|uxp|esrv|samu)|amd(?:xc|xx|vlk|dx|dxc|dvr|ocl|hip|ihk|frt|um|gpu|comgr|fidelityfx|enc|ags|rt|hdl|media|cap))(?:[0-9]{1,3}|(?:32|64)?(?:_?v[0-9]+|_?x64)|xx|xx64|32xx|64xx|xx32|64_6|64_7)?)\.dll$",Options);
        static readonly Regex AppAmd=new(@"^(RadeonSoftware|AMDRSServ|AMDRSSrcExt|AMDRSSrc|AMDNoiseSuppression|AMDSoftware|RadeonSettings|AMDRadeonSoftware|AMDAIInferencing|amdfendrsr|atieclxx|atiesrxx|amdow|AMDRSHost|amdacpusrsvc)\.exe$",Options);
        static readonly Regex PiloteAmd=new(@"\b(amdwddmg|amdkmdag|amdkmdap|atikmdag|atikmpag|amduw\d*g?|amdxc(?:32|64)?|AMD_WATCHDOG|AMD_REPORT_UM)(?=\b|_)",Options);
        static readonly Regex NomDump=new(@"(?:WATCHDOG\w*|AMD_REPORT_UM|AMD_WATCHDOG|[A-Z0-9_]+)-(?<date>20\d{6}-\d{4})(?!\d)",Options);
        // Le suffixe numérique distingue les fichiers créés dans une même minute.
        static readonly Regex DumpPrecis=new(@"(?:^|[\\/\s""])(?<nom>(?:WATCHDOG\w*|AMD_REPORT_UM|AMD_WATCHDOG)-(?<date>20\d{6}-\d{4})(?:-\d{1,8})?\.dmp)(?=[\s"",;]|$)",Options);
        static readonly Regex AutrePilote=new(@"\b(?:nvlddmkm|nvd3dum|nvwgf2um|igdkmd|igfx|igc64|iigd_dch)",Options);
        static readonly Regex CodeVideo=new(@"^(B4|10E|113|116|119|187)$",Options);
        static string NettoyerExe(string fichier)
        {
            var nom=fichier.Split('\\','/').Last().Trim();
            return Regex.IsMatch(nom,@"^[\p{L}\d._() +\-]{1,72}\.exe$",Options)?nom:"";
        }
        static string CleWer(string id)=>Guid.TryParse(id,out var g) && g!=Guid.Empty?"WER-"+g.ToString("N"):"";
        static string Hex(string code)=>Regex.Replace(code.Trim(),@"^(?:0x)?0*","",Options).ToUpperInvariant();
        static DateTime DateDump(string fichiers,DateTime defaut)
        {
            var m=NomDump.Match(fichiers);
            if(m.Success && DateTime.TryParseExact(m.Groups["date"].Value,"yyyyMMdd-HHmm",CultureInfo.InvariantCulture,DateTimeStyles.AssumeLocal,out var d))
            {
                var utc=d.ToUniversalTime();
                // Les noms des dumps sont datés à la minute, le journal à la seconde.
                if(utc<defaut) return utc;
            }
            return defaut;
        }

        static bool EstProduitLocal(string famille)=>famille is "ryzen" or "chipset" or "installation" or "processeur" or "materiel";
        static string FamilleProduit(string app)
        {
            if(Regex.IsMatch(app,@"^(AMD ?Ryzen ?Master(?:Driver)?|RyzenMaster|AMDRyzenMasterSDK|AMDRyzenMasterServ(?:ice)?)\.exe$",Options))return "ryzen";
            if(Regex.IsMatch(app,@"^AMD[ _-]?Chipset[ _-]?(Software|Drivers?|Installer)(?:[ _-]?(Installer|Setup))?\.exe$",Options))return "chipset";
            if(Regex.IsMatch(app,@"^(AMDSoftwareInstaller|AMDInstaller|AMDInstallManager|AMDSoftwareInstallManager|AMDSoftwareCompatibilityTool)\.exe$",Options))return "installation";
            return "";
        }

        public static Trace Identifier(Evenement e,Machine m)
        {
            if(e==null || m==null || e.Date==default)return null;
            string p=e.Fournisseur;
            string cle=e.Journal+"-"+e.Ligne+"-"+e.Date.Ticks;
            Trace Nouveau(string famille,string source,string raison,int priorite,bool auto)
                =>new Trace{Cle=cle,Quand=e.Date,Famille=famille,Source=source,Raison=raison,Priorite=priorite,Eligible=auto&&m.Radeon};
            bool wer=e.Journal=="Application" && p=="Windows Error Reporting" && e.Numero==1001;
            string nom=wer?e.Champ("EventName").Trim().ToUpperInvariant():"";
            var id=CleWer(e.Champ("ReportId"));
            if(wer && id!="")cle=id;
            bool crash=nom is "APPCRASH" or "BEX" or "BEX64";
            bool blocage=nom is "APPHANGB1" or "APPHANGXPROCB1" || (p=="Application Hang" && e.Numero==1002);
            if(e.Journal=="Application" && (crash || blocage || p=="Application Error" && e.Numero==1000))
            {
                string app=NettoyerExe(wer?e.Champ("P1"):e.Champ("AppName")!=""?e.Champ("AppName"):e.Champ("0"));
                string dll=(wer?(crash?e.Champ("P4"):""):e.Champ("ModuleName")).Split('\\','/').Last().Trim();
                string produit=FamilleProduit(app);
                bool local=EstProduitLocal(produit);
                if(!local && (!m.Radeon || (!AppAmd.IsMatch(app) && !ModuleAmd.IsMatch(dll))))return null;
                if(!wer){
                    string refWer=CleWer(e.Champ("IntegratorReportId"));
                    if(refWer=="")refWer=id;
                    if(refWer!="")cle=refWer;
                }
                string source=wer?"WER "+nom:p+" "+e.Numero;
                string raison=produit switch{
                    "ryzen"=>"Incident dans AMD Ryzen Master",
                    "chipset"=>"Incident du logiciel de chipset AMD",
                    "installation"=>"Interruption du programme d’installation AMD",
                    _=>blocage?"Blocage d’une application Radeon":"Plantage avec un composant Radeon"
                };
                var t=Nouveau(local?produit:"app",source,raison,70,!local && !AutrePilote.IsMatch(dll) && (!wer || id!=""));
                t.Application=app;
                if(Regex.IsMatch(dll,@"^[\w.-]{1,70}\.(dll|exe)$",Options))t.Module=dll;
                var erreur=Hex(wer?(nom=="APPCRASH"?e.Champ("P7"):""):e.Champ("ExceptionCode"));
                if(Regex.IsMatch(erreur,"^[A-F0-9]{1,8}$"))t.Exception="0x"+erreur;
                return t;
            }
            if(e.Journal=="Application" && p=="MsiInstaller" && e.Numero==11708){
                var match=Regex.Match(e.Donnees??"", @"\bAMD[ _-]+(Chipset\b|Ryzen[ _-]+Master\b|Software\b|Radeon\b|Display Driver\b|Graphics Driver\b)",Options);
                if(!match.Success)return null;
                string produit=match.Groups[1].Value.ToUpperInvariant();
                string famille=produit=="CHIPSET"?"chipset":produit.StartsWith("RYZEN")?"ryzen":"installation";
                return Nouveau(famille,"MsiInstaller 11708","Échec de l’installation d’un logiciel AMD",50,false);
            }
            if(p=="Microsoft-Windows-Kernel-PnP" && e.Numero==411 && e.Journal=="Microsoft-Windows-Kernel-PnP/Configuration"){
                string instance=e.Champ("DeviceInstanceId");
                if(!Regex.IsMatch(instance,@"^PCI\\VEN_1002&",Options) ||
                    !string.Equals(e.Champ("ClassGuid").Trim('{','}'),"4d36e968-e325-11ce-bfc1-08002be10318",StringComparison.OrdinalIgnoreCase))return null;
                return Nouveau("installation","Kernel-PnP 411","Échec du démarrage du périphérique graphique AMD",50,false);
            }
            if(e.Journal=="System" && p=="Microsoft-Windows-WHEA-Logger"){
                if((e.Numero==18 || e.Numero==19) && m.ProcesseurAmd && uint.TryParse(e.Champ("ApicId"),out var apic)
                    && apic!=uint.MaxValue && (e.Champ("ErrorSource") is "1" or "3"))
                    return Nouveau("processeur","WHEA-Logger "+e.Numero,"Erreur matérielle signalée par un cœur du processeur AMD",55,false);
                if(e.Numero==17 && Regex.IsMatch(e.Champ("PrimaryDeviceName"),@"^PCI\\VEN_(1002|1022)&",Options))
                    return Nouveau("materiel","WHEA-Logger 17","Erreur PCI Express corrigée sur un périphérique AMD",45,false);
                return null;
            }
            if(e.Journal=="System" && p=="Service Control Manager" && (e.Numero is 7000 or 7001 or 7023 or 7024 or 7031 or 7034)){
                string service=e.Champ("param1");
                if(Regex.IsMatch(service,@"^AMD ?Ryzen ?Master(?:Driver(?:V\d+)?| SDK(?: Service)?)?$",Options))
                    return Nouveau("ryzen","Service Control Manager "+e.Numero,"Échec d’un service AMD Ryzen Master",55,false);
                if(Regex.IsMatch(service,@"^(amdpsp|amdgpio2|amdi2c|amdsata|amdsmbus|amd3dvcache|amdppm|amdpcidev|AMD 3D V-Cache Performance Optimizer Service|AMD PPM Provisioning File Driver)$",Options))
                    return Nouveau("chipset","Service Control Manager "+e.Numero,"Échec d’un service de plateforme AMD",55,false);
                if(m.Radeon && Regex.IsMatch(service,@"^(AMD External Events Utility|AMD Crash Defender Service|amdkmdag|amdwddmg|amduw\d+g)$",Options))
                    return Nouveau("amd","Service Control Manager "+e.Numero,"Échec d’un service graphique AMD",60,true);
                return null;
            }
            if(!m.Radeon)return null;
            if(e.Journal=="System" && p=="Display" && e.Numero==4101)
            {
                var pilote=PiloteAmd.Match(e.Donnees??"");
                if(!pilote.Success || AutrePilote.IsMatch(e.Donnees??""))return null;
                var t=Nouveau("video","Display 4101","Le pilote graphique a cessé de répondre puis a récupéré",85,true);
                t.Module=pilote.Value;
                return t;
            }
            string fichiers=e.Champ("AttachedFiles");
            bool preuve=PiloteAmd.IsMatch(fichiers);
            if(AutrePilote.IsMatch(fichiers) || (!m.UniquementAmd && !preuve))return null;
            if(wer && nom=="LIVEKERNELEVENT")
            {
                string code=Hex(e.Champ("P1"));
                if(!Regex.IsMatch(code,@"^[0-9A-F]{1,8}$"))return null;
                Trace t;
                string signal="LiveKernelEvent 0x"+code;
                switch(code)
                {
                    case "141": t=Nouveau("video",signal,"Délai de réponse dépassé sur un moteur du GPU",95,true);break;
                    case "117": t=Nouveau("video",signal,"Le pilote d’affichage n’a pas répondu dans le délai prévu",94,true);break;
                    case "142": t=Nouveau("video",signal,"Accès de l’application au GPU bloqué après un délai",90,true);break;
                    case "187": t=Nouveau("video",signal,"Délai dépassé au démarrage du gestionnaire de fenêtres",88,true);break;
                    case "1B0": t=Nouveau("video",signal,"Échec du pilote vidéo signalé par Windows",91,true);break;
                    case "193": t=Nouveau("dxg",signal,"Diagnostic du noyau graphique DirectX",15,false);break;
                    case "21C8": t=Nouveau("ecran",signal,"Diagnostic d’écran noir déclenché au clavier",21,false);break;
                    case "1A8": case "1B8":
                        t=Nouveau("ecran",signal,"Diagnostic d’écran noir sans plantage confirmé",20,false);break;
                    case "A1000001": case "A2000002":
                        if(!Regex.IsMatch(fichiers,@"\bAMD_(WATCHDOG|REPORT_UM)[-_.]",Options))return null;
                        t=Nouveau("amd",signal,"Windows a enregistré un diagnostic du pilote AMD",60,true);break;
                    default:
                        if(!preuve)return null;
                        t=Nouveau("inconnu",signal,"Diagnostic citant un pilote graphique AMD",15,false);break;
                }
                t.Quand=DateDump(fichiers,e.Date);
                var dump=DumpPrecis.Match(fichiers);
                if(dump.Success && DateTime.TryParseExact(dump.Groups["date"].Value,"yyyyMMdd-HHmm",CultureInfo.InvariantCulture,DateTimeStyles.AssumeLocal,out var date)
                    && date.ToUniversalTime()<=e.Date.AddMinutes(2))
                    t.Alias="FICHIER-"+code+"-"+dump.Groups["nom"].Value.ToUpperInvariant();
                if(id==""){
                    if(t.Alias=="")t.Eligible=false;
                    else t.Cle=t.Alias;
                }
                return t;
            }
            string bsod=null,origine="";
            if(wer && nom=="BLUESCREEN"){
                bsod=Hex(e.Champ("P1")); origine="BlueScreen";
            } else if(e.Journal=="System" && p=="Microsoft-Windows-Kernel-Power" && e.Numero==41 && int.TryParse(e.Champ("BugcheckCode"),out var bug)){
                bsod=bug.ToString("X"); origine="Kernel-Power 41";
            } else if(e.Journal=="System" && p=="Microsoft-Windows-WER-SystemErrorReporting" && e.Numero==1001) {
                bsod=Hex(Regex.Match(e.Champ("param1"),@"^\s*0x[0-9a-f]{1,8}",Options).Value);
                origine="BugCheck 1001";
            }
            if(string.IsNullOrEmpty(bsod) || !Regex.IsMatch(bsod,@"^[A-F0-9]{1,8}$"))return null;
            if(!CodeVideo.IsMatch(bsod) && !(bsod=="EA" && preuve))
                return preuve?Nouveau("inconnu",origine+" 0x"+bsod,"Arrêt de Windows citant un pilote AMD",40,false):null;
            var arret=Nouveau("arret",origine+" 0x"+bsod,bsod=="116"?"Échec de la récupération du pilote vidéo (TDR)":"Arrêt de Windows avec un code d’erreur graphique",100,!wer || id!="");
            // Only a precise minidump basename can identify a reissued stop.
            var mini=Regex.Match(fichiers+" "+e.Champ("param2"),
                @"(?:^|[\\/\s""])(\d{6}-\d{1,12}-\d{2,4}\.dmp)(?=[\s"",;]|$)",Options);
            if(mini.Success)arret.Alias="MINIDUMP-"+bsod+"-"+mini.Groups[1].Value.ToUpperInvariant();
            return arret;
        }
        // Cette source complète le journal lorsque WER diffère ou répète sa publication.
        public static IEnumerable<Trace> FileWer(DateTime depuis,Machine m)
        {
            var dossier=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),@"Microsoft\Windows\WER\ReportQueue");
            DirectoryInfo[] element;
            try {element=new DirectoryInfo(dossier).GetDirectories("Kernel_*");}
            catch(DirectoryNotFoundException){yield break;}
            foreach(var dir in element)
            {
                var r=Regex.Match(dir.Name,@"^Kernel_(141|117|142|187|193|1b0|1a8|1b8|21c8)_.+_([a-f0-9-]{36})$",Options);
                if(!r.Success || dir.CreationTimeUtc<depuis || CleWer(r.Groups[2].Value)=="")continue;
                var e=new Evenement{Date=dir.CreationTimeUtc,Journal="Application",Fournisseur="Windows Error Reporting",Numero=1001};
                e.Champs["EventName"]="LiveKernelEvent"; e.Champs["P1"]=r.Groups[1].Value;
                e.Champs["ReportId"]=r.Groups[2].Value;
                var t=Identifier(e,m);
                if(t!=null) yield return t;
            }
        }
        public static List<Trace> Collecter(DateTime depuis,Machine m,Action<string> indisponible=null,
            Func<string,DateTime> reprise=null)
        {
            var liste=new List<Trace>();
            foreach(var canal in new[]{
                ("System","4101 1001 41 17 18 19 7000 7001 7023 7024 7031 7034"),
                ("Application","1000 1001 1002 11708"),
                ("Microsoft-Windows-Kernel-PnP/Configuration","411")
            })
            {
                string journal=canal.Item1;
                var debut=reprise?.Invoke(journal)??depuis;
                string ids=string.Join(" or ",canal.Item2.Split(' ').Select(n=>"EventID="+n));
                long delta=Math.Max(0,(long)(DateTime.UtcNow-debut).TotalMilliseconds)+2000;
                var filtre="*[System[TimeCreated[timediff(@SystemTime) <= "+delta+"] and ("+ids+")]]";
                try{
                    var q=new EventLogQuery(journal,PathType.LogName,filtre){ReverseDirection=true};
                    using var lecteur=new EventLogReader(q);
                    while(true)
                    {
                        using var ev=lecteur.ReadEvent();
                        if(ev==null)break;
                        try{
                            if(!ev.TimeCreated.HasValue || ev.TimeCreated.Value.ToUniversalTime()<debut)continue;
                            if(ev.ProviderName is not ("Application Error" or "Application Hang" or "Windows Error Reporting" or "Display" or
                                "Microsoft-Windows-Kernel-Power" or "Microsoft-Windows-WER-SystemErrorReporting" or "Microsoft-Windows-WHEA-Logger" or
                                "Microsoft-Windows-Kernel-PnP" or "Service Control Manager" or "MsiInstaller"))continue;
                            var t=Identifier(Evenement.Lire(ev),m);
                            if(t!=null)liste.Add(t);
                        }catch(Exception ex) when(ex is EventLogException or System.Xml.XmlException or FormatException or ArgumentException){
                            indisponible?.Invoke(journal);
                        }
                    }
                }catch(Exception ex) when(ex is EventLogException or UnauthorizedAccessException or System.Security.SecurityException or IOException){
                    indisponible?.Invoke(journal);
                }
            }
            try{liste.AddRange(FileWer(reprise?.Invoke("File WER")??depuis,m));}catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or System.Security.SecurityException){
                indisponible?.Invoke("File WER");
            }
            return liste.OrderBy(t=>t.Quand).ToList();
        }
    }
}
