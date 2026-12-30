// AMD Bug Reporter+ | Diffusion gratuite, revente interdite. Voir LICENSE.
using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using System.IO;
using System.Linq;

namespace AmdBugReporter
{
    // Ces rapprochements alimentent uniquement le tableau. Ils ne modifient jamais une fiche ou sa transmission.
    internal sealed class ReperesLocaux
    {
        public DateTime DateLecture;
        public readonly List<DateTime> Hdr=new(), Redemarrages=new();
        readonly Dictionary<string,(int nombre,Statut etat)> groupes=new(StringComparer.OrdinalIgnoreCase);
        public bool Groupe(Rapport r)=>r!=null && !(r.Tentative!=default && r.Etat==Statut.Confirme)
            && groupes.ContainsKey(r.Id);
        public int Nombre(Rapport r)=>Groupe(r)?groupes[r.Id].nombre:0;
        public Statut Etat(Rapport r)=>Groupe(r)?groupes[r.Id].etat:r.Etat;
        internal void LireSuivi(IEnumerable<string> lignes)
        {
            var ids=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var etat=Statut.Demande;
            foreach(string ligne in lignes)
            {
                if(ligne.Length>32 && ligne[32]==' ' && Guid.TryParseExact(ligne.Substring(0,32),"N",out var id))
                    ids.Add(id.ToString("N"));
                if(ligne.Contains("Le formulaire AMD a confirmé l’envoi"))etat=Statut.Confirme;
                else if(ligne.Contains("AMD indique que le rapport groupé n’a pas encore été envoyé"))etat=Statut.AVerifier;
                else if(ligne.Contains("Échec signalé par le formulaire"))etat=Statut.Echec;
                else if(ligne.Contains("Réception non confirmée") || ligne.Contains("État incertain"))etat=Statut.Demande;
            }
            foreach(string id in ids)groupes[id]=(ids.Count,etat);
        }
        public static ReperesLocaux Lire(DateTime maintenant)
        {
            var index=new ReperesLocaux{DateLecture=maintenant};
            try
            {
                foreach(string f in Directory.EnumerateFiles(Stockage.Dossier,"Radeon-*.journal.txt"))
                    index.LireSuivi(File.ReadLines(f));
            }catch(IOException){}catch(UnauthorizedAccessException){}
            try
            {
                var filtre="*[System[TimeCreated[timediff(@SystemTime) <= 2592000000] and (EventID=41 or EventID=4123)]]";
                var q=new EventLogQuery("System",PathType.LogName,filtre){ReverseDirection=true};
                using var lecteur=new EventLogReader(q);
                while(true)
                {
                    using var ev=lecteur.ReadEvent();
                    if(ev==null)break;
                    if(!ev.TimeCreated.HasValue)continue;
                    var date=ev.TimeCreated.Value.ToUniversalTime();
                    if(ev.Id==4123 && ev.ProviderName=="Display" && (ev.FormatDescription()??"").IndexOf("HDR",StringComparison.OrdinalIgnoreCase)>=0)
                        index.Hdr.Add(date);
                    if(ev.Id==41 && ev.ProviderName=="Microsoft-Windows-Kernel-Power" && Evenement.Lire(ev).Champ("BugcheckCode")=="0")
                        index.Redemarrages.Add(date);
                }
            }catch(EventLogException){}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}
            return index;
        }
        public static bool Delai(Rapport r)=>r.Sources.Contains("LiveKernelEvent 0x141");
        public static int Periodes(IEnumerable<Rapport> rapports)
        {
            var total=0;var debut=DateTime.MinValue;
            foreach(var d in rapports.Where(Delai).Select(x=>x.Quand).OrderBy(x=>x))
                if(total==0||(d-debut).TotalSeconds>90){debut=d;total++;}
            return total;
        }
        public string Contexte(Rapport r,List<Rapport> rapports)
        {
            if(r==null)return Langue.T("next");
            var infos=new List<string>();
            if(r.Application!="")infos.Add(r.Application);
            else if(r.Jeu!="")infos.Add(Langue.T("foreground",r.Jeu));
            if(r.Module!="")infos.Add(r.Module);
            if(r.Exception!="")infos.Add(r.Exception);
            if(r.Familles.Any(f=>f is "ryzen" or "chipset" or "installation"))infos.Add(Langue.T("checkProduct"));
            else if(r.Familles.Any(f=>f is "processeur" or "materiel"))infos.Add(Langue.Court(r)+" · "+Langue.T("cause"));
            else if(r.Familles.Contains("ecran")){
                if(Hdr.Any(t=>Math.Abs((t-r.Quand).TotalSeconds)<=60))infos.Add("HDR ± 1 min");
                if(Redemarrages.Any(t=>t>=r.Quand && (t-r.Quand).TotalSeconds<=180))infos.Add(Langue.T("restart"));
                infos.Add(Langue.T(infos.Count>0?"unclear":"diagInfo"));
            } else if(r.Familles.Any(f=>f is "dxg" or "inconnu"))infos.Add(Langue.T("diagInfo"));
            else if(Delai(r) && infos.Count==0){
                int n=rapports.Count(Delai),groupes=Periodes(rapports);
                if(rapports.Any(x=>x!=r && Delai(x) && Math.Abs((x.Quand-r.Quand).TotalSeconds)<=90))
                    return Langue.T("near");
                if(n>1 && groupes<n)return Langue.T("periods",n,groupes);
                return Langue.T("gpuInfo")+" "+Langue.T("cause");
            } else infos.Add(Langue.T("cause"));
            return string.Join("   ·   ",infos);
        }
    }
}
