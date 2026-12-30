// AMD Bug Reporter+ | Diffusion gratuite, revente interdite. Voir LICENSE.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;

namespace AmdBugReporter
{
    internal static class Langue
    {
        public const string Produit="AMD Bug Reporter+";
        public static readonly string[] Codes={"en","fr","de","es","it","pt","nl","pl","ru","ja","ko","zh-Hans","zh-Hant"};
        public static readonly string Version=typeof(Langue).Assembly.GetName().Version.ToString(3);
        static readonly Dictionary<string,Dictionary<string,string>> Textes=Codes.ToDictionary(code=>code,Charger);
        static readonly string Windows=CultureInfo.CurrentUICulture.Name;
        public static string Code {get;private set;}=Resoudre(Windows);
        public static CultureInfo Culture {get;private set;}=CulturePour(Code);
        public static string Choix {get;private set;}="";
        public static string Nom(string code)=>Textes[code]["lang"];
        public static ICollection<string> Cles(string code)=>Textes[code].Keys;
        static Dictionary<string,string> Charger(string code)
        {
            using var flux=typeof(Langue).Assembly.GetManifestResourceStream("AmdBugReporter.lang."+code);
            using var lecteur=new StreamReader(flux);
            var traduction=new Dictionary<string,string>();
            string ligne;
            while((ligne=lecteur.ReadLine())!=null){
                int eq=ligne.IndexOf('=');
                if(eq>0 && eq<ligne.Length-1)traduction.Add(ligne.Substring(0,eq),ligne.Substring(eq+1));
            }
            return traduction;
        }
        public static string Resoudre(string langue)
        {
            string[] parties=(langue??"").Trim().ToLowerInvariant().Replace('_','-').Split('-');
            if(parties[0]=="zh"){
                if(parties.Contains("hans"))return "zh-Hans";
                return parties.Any(s=>s is "hant" or "hk" or "tw" or "mo" or "cht")?"zh-Hant":"zh-Hans";
            }
            return Codes.Contains(parties[0])?parties[0]:"en";
        }
        static CultureInfo CulturePour(string code)
        {
            if(Resoudre(Windows)==code && Windows.Split('-')[0].Equals(code,StringComparison.OrdinalIgnoreCase))
                return CultureInfo.CreateSpecificCulture(Windows);
            return CultureInfo.CreateSpecificCulture(code switch{"zh-Hans"=>"zh-CN","zh-Hant"=>"zh-TW","pt"=>"pt-BR",_=>code});
        }
        public static void Choisir(string choix)
        {
            Choix=Codes.Contains(choix)?choix:"";
            Code=Resoudre(Choix==""?Windows:Choix);
            Culture=CulturePour(Code);
        }
        public static string T(string cle,params object[] args)
        {
            if(!Textes[Code].TryGetValue(cle,out string texte))texte=Textes["en"][cle];
            return args.Length==0?texte:string.Format(Culture,texte,args);
        }
        public static string Etat(Statut etat)=>T(etat switch {
            Statut.Historique=>"archive",Statut.Local=>"local",Statut.EnAttente=>"pending",Statut.AVerifier=>"review",
            Statut.Demande=>"uncertain",Statut.Confirme=>"confirmed",Statut.Echec=>"failed",_=>"local"
        });
        public static string Court(Rapport r)
        {
            if(r.Familles.Contains("arret"))return T("stop");
            if(r.Familles.Contains("video")){
                if(ReperesLocaux.Delai(r))return T("timeout");
                return T(r.Sources.Any(s=>s.EndsWith("0x1B0")||s.EndsWith("0x187")||s.EndsWith("0x142"))?"graphics":"driverTimeout");
            }
            if(r.Familles.Contains("app"))return r.Application==""?T("software"):r.Application;
            if(r.Familles.Contains("ryzen"))return "AMD Ryzen Master";
            return T(r.Familles.FirstOrDefault() switch{
                "dxg"=>"directx","ecran"=>"black","chipset"=>"chip","processeur"=>"processor",
                "materiel"=>"device","installation"=>"install",_=>"diag"
            });
        }
        // Les anciennes fiches gardent leur texte d'origine sur disque.
        // On réinterprète les familles et codes pour la langue de l'interface.
        public static string Titre(Rapport r)
        {
            if(r.Familles.Contains("arret"))return T("stopVideo");
            if(ReperesLocaux.Delai(r))return T("gpuTitle");
            if(r.Sources.Contains("LiveKernelEvent 0x117"))return T("driverTitle");
            if(r.Sources.Contains("LiveKernelEvent 0x1B0"))return T("failure");
            if(r.Sources.Contains("LiveKernelEvent 0x142"))return T("blocked");
            if(r.Sources.Contains("LiveKernelEvent 0x187"))return T("windowTimeout");
            if(r.Sources.Contains("Display 4101"))return T("recovered");
            if(r.Familles.Contains("app"))return T(r.Sources.Any(s=>s.IndexOf("hang",StringComparison.OrdinalIgnoreCase)>=0)?"hang":"appCrash");
            if(r.Sources.Contains("MsiInstaller 11708"))return T("setup");
            if(r.Sources.Contains("Kernel-PnP 411"))return T("deviceFail");
            if(r.Familles.Any(f=>f=="processeur"||f=="materiel"))return T("hardware");
            if(r.Familles.Any(f=>f=="ryzen"||f=="installation"||f=="chipset"))return T("problem",Court(r));
            if(r.Sources.Any(s=>s.StartsWith("Service Control Manager")))return T("service");
            return Court(r);
        }
        public static string Bilan(Rapport r)
        {
            if(r==null)return T("systemInfo");
            if(r.CodeNote!="" && Textes["en"].ContainsKey(r.CodeNote))return T(r.CodeNote);
            // Compatibilité avec les notes persistées avant la version 1.4.
            string note=r.Note??"";
            if(note.StartsWith("Réseau indisponible"))return T("network");
            if(note.StartsWith("Un autre formulaire"))return T("busy");
            if(note.StartsWith("La carte ou le pilote"))return T("changed");
            if(note.StartsWith("Une tentative existe"))return T("duplicate");
            if(note.StartsWith("Vérification du pilote"))return T("prepare");
            return T(r.Etat switch{
                Statut.Historique=>"early",Statut.Local=>r.Eligible?"disabled":"localNote",
                Statut.EnAttente=>r.Essais>0?"formCheck":"queued",Statut.Confirme=>"confirmedNote",
                Statut.AVerifier when r.Tentative==default=>"formCheck",_=>"noRetry"
            });
        }
    }
}
