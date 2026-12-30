// Sentinelle | Diffusion gratuite, revente interdite. Voir LICENSE.
using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Sentinelle
{
    // Ces rapprochements alimentent uniquement le tableau. Ils ne modifient jamais une fiche ou sa transmission.
    internal sealed class ReperesLocaux
    {
        public DateTime DateLecture;
        public readonly List<DateTime> Hdr=new(), Redemarrages=new();
        readonly Dictionary<string,(int nombre,Statut etat)> groupes=new(StringComparer.OrdinalIgnoreCase);
        public bool Groupe(Rapport r)=>r!=null && groupes.ContainsKey(r.Id);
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
            if(r==null)return "Les prochaines anomalies graphiques apparaîtront ici.";
            if(r.Familles.Contains("processeur"))return "Windows a signalé un événement matériel sur un processeur AMD. La cause peut aussi concerner un autre composant.";
            if(r.Familles.Contains("materiel"))return "Un composant AMD figure dans l’événement PCI Express. L’origine exacte reste inconnue.";
            if(r.Familles.Contains("chipset"))return "Windows mentionne un composant du chipset AMD. Consulte le journal d’installation ou du service avant de signaler le problème.";
            if(r.Familles.Contains("installation"))return "Windows signale un problème d’installation ou de démarrage d’un composant AMD. Vérifie le produit concerné.";
            if(r.Familles.Contains("ryzen"))return "Cet incident concerne le logiciel Ryzen Master. Il ne prouve pas une défaillance du processeur.";
            if(r.Familles.Contains("inconnu"))return "Un pilote AMD est mentionné. Ce code ne permet pas de choisir automatiquement une catégorie fiable.";
            if(r.Sources.Contains("LiveKernelEvent 0x142"))return "Windows a limité l’accès d’une application au processeur graphique après un délai de réponse.";
            if(r.Sources.Contains("LiveKernelEvent 0x1B0"))return "Le sous-système graphique a créé un diagnostic après une défaillance du pilote vidéo.";
            var infos=new List<string>();
            if(r.Application!="")infos.Add(r.Application);
            else if(r.Jeu!="")infos.Add(r.Jeu+" au premier plan");
            if(r.Module!="")infos.Add(r.Module);
            if(r.Exception!="")infos.Add(r.Exception);
            if(infos.Count>0)return string.Join("   ·   ",infos)+". Cause non établie.";
            if(r.Familles.Contains("dxg"))return "Windows a produit un diagnostic DirectX. Le code seul ne permet pas de conclure à un crash AMD.";
            if(Delai(r)){
                int n=rapports.Count(Delai);
                int groupes=Periodes(rapports);
                if(rapports.Any(x=>x!=r && Delai(x) && Math.Abs((x.Quand-r.Quand).TotalSeconds)<=90))
                    return "Autre délai GPU à moins de 90 secondes. Les deux traces peuvent décrire le même blocage.";
                if(n>1 && groupes<n)return n+" délais GPU sur "+groupes+" période"+(groupes>1?"s":"")+" dans l’historique. Les traces rapprochées ne prouvent pas des pannes distinctes.";
                return "Windows a détecté un moteur graphique trop lent à répondre. La cause exacte reste inconnue.";
            }
            if(r.Familles.Contains("ecran")){
                bool hdr=Hdr.Any(t=>Math.Abs((t-r.Quand).TotalSeconds)<=60);
                bool reboot=Redemarrages.Any(t=>t>=r.Quand && (t-r.Quand).TotalSeconds<=180);
                if(hdr && reboot)return "Notification HDR à moins d’une minute et redémarrage inattendu dans les 3 minutes. Lien non établi.";
                if(hdr)return "Windows a signalé la disponibilité du HDR à moins d’une minute. Aucun lien de cause à effet établi.";
                if(reboot)return "Un redémarrage inattendu a suivi dans les 3 minutes. La cause reste indéterminée.";
                return "Les codes d’écran noir peuvent provenir d’un diagnostic manuel. Ils ne suffisent pas à confirmer un plantage.";
            }
            return "Application inconnue. Ce signal ne suffit pas à identifier la cause exacte.";
        }
    }
}
