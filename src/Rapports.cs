// AMD Bug Reporter+ | Diffusion gratuite, revente interdite. Voir LICENSE.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Serialization;

namespace AmdBugReporter
{
    public enum Statut { Historique, Local, EnAttente, AVerifier, Demande, Confirme, Echec }
    public sealed class Rapport
    {
        public string Id=Guid.NewGuid().ToString("N");
        public DateTime Quand, ProchainEssai, Tentative;
        public string Raison="", Application="", Module="", Exception="", Carte="", Pilote="", Windows="", Note="", Jeu="";
        public string CodeNote="";
        public List<string> Sources=new();
        public List<string> Familles=new();
        public List<string> Signaux=new();
        public Statut Etat;
        public bool Eligible;
        public int Priorite, Essais;
        public string NomEtat()=>Langue.Etat(Etat);
        internal void Ajouter(Trace t)
        {
            if(!Signaux.Contains(t.Cle))Signaux.Add(t.Cle);
            if(t.Alias!="" && !Signaux.Contains(t.Alias))Signaux.Add(t.Alias);
            if(!Sources.Contains(t.Source))Sources.Add(t.Source);
            if(!Familles.Contains(t.Famille))Familles.Add(t.Famille);
            if(t.Priorite>Priorite){Priorite=t.Priorite;Raison=t.Raison;}
            if(t.Application!="")Application=t.Application;
            if(t.Jeu!="")Jeu=t.Jeu;
            if(t.Module!="")Module=t.Module;
            if(t.Exception!="")Exception=t.Exception;
            Eligible|=t.Eligible;
        }
        internal Modele ModeleRadeon {
            get {
                if(Familles.Contains("arret"))return Modele.Arret;
                if(Familles.Contains("video"))return Sources.Contains("Display 4101")?Modele.Recuperation:Modele.Delai;
                if(Familles.Contains("app"))return Sources.Any(s=>s.IndexOf("hang",StringComparison.OrdinalIgnoreCase)>=0)
                    ?Modele.Blocage:Modele.Application;
                if(Familles.Contains("ecran"))return Modele.Ecran;
                if(Familles.Contains("installation"))return Modele.Installation;
                if(Familles.Contains("amd") && Sources.Any(s=>s.StartsWith("Service Control Manager")))return Modele.Service;
                return Modele.Diagnostic;
            }
        }
        internal bool PiloteVerifie(Machine m)=>m.Radeon && !string.IsNullOrWhiteSpace(Carte) &&
            !string.IsNullOrWhiteSpace(Pilote) && Carte==m.Carte && Pilote==m.Pilote;
        internal bool PeutPreRemplir=>Tentative==default && (Etat is Statut.Local or Statut.Historique or Statut.AVerifier)
            && CodeNote!="duplicate" && !(CodeNote=="localNote" && string.IsNullOrEmpty(Note))
            && Familles.Any(f=>f is "arret" or "video" or "app" or "amd" or "dxg" or "ecran" ||
                f=="installation" && Sources.Contains("Kernel-PnP 411"))
            && !Familles.Any(f=>f is "chipset" or "ryzen" or "materiel" or "processeur");
        internal Brouillon Composer()
        {
            var quand=Quand.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss zzz",CultureInfo.InvariantCulture);
            string contexte=Application!=""?Application:Jeu!=""?Jeu:"Windows";
            string description=Langue.Titre(this)+". "+string.Join(" + ",Sources.Take(4))+".";
            var infos=new List<string>{quand};
            if(ModeleRadeon==Modele.Recuperation && !description.StartsWith(Langue.T("recovered")))infos.Add(Langue.T("recovered"));
            if(ModeleRadeon==Modele.Delai && Sources.Contains("LiveKernelEvent 0x141"))infos.Add(Langue.T("gpuInfo"));
            if(Application!="")infos.Add(Langue.T("app")+" · "+Application);
            else if(Jeu!="")infos.Add(Langue.T("foreground",Jeu)+". "+Langue.T("unclear"));
            else infos.Add(Langue.T("unknownApp"));
            if(Module!="")infos.Add(Langue.T("module")+" · "+Module);
            if(Exception!="")infos.Add(Exception);
            if(Carte!="")infos.Add(Carte+" · "+Langue.T("driver")+" "+Pilote+" · "+Windows);
            infos.Add(Langue.T("reportEnd"));
            string etapes=string.Join(" / ",infos);
            return new Brouillon{Jeu=contexte,Description=description,Etapes=etapes,Modele=ModeleRadeon};
        }
    }

    [XmlRoot("Sentinelle")]
    public sealed class Registre
    {
        public DateTime Debut, DerniereLecture;
        public bool Automatique;
        public bool BarreDesTaches=true;
        public bool SuiviSuspendu;
        public bool ResterActif=true;
        public bool IconeSeule=true;
        public DateTime RepriseSuivi;
        internal DateTime Seuil=>Debut>RepriseSuivi?Debut:RepriseSuivi;
        internal bool Recuperation;
        public int VersionFile;
        internal static void GarderLocal(Rapport r)
        {
            r.Etat=Statut.Local;
            r.CodeNote="localNote";
            r.Note="";
            r.Eligible=false;
        }
        public void Suspendre(bool pause,DateTime maintenant)
        {
            if(SuiviSuspendu==pause)return;
            SuiviSuspendu=pause;
            if(!pause){RepriseSuivi=DerniereLecture=maintenant;return;}
            foreach(var r in Rapports.Where(x=>x.Etat==Statut.EnAttente)){
                GarderLocal(r);
                r.Note="Suivi suspendu avant envoi.";
            }
        }
        public string LangueInterface="";
        public bool BloquerMisesAJour;
        public DateTime DerniereVerification;
        public List<string> Connus=new();
        public List<Rapport> Rapports=new();
        public static Registre Neuf(DateTime instant,bool auto)
            =>new Registre{Debut=instant,Automatique=auto,VersionFile=1};
        public void Basculer(bool auto,DateTime maintenant)
        {
            if(Automatique==auto)return;
            Automatique=auto;
            Debut=maintenant;
            foreach(var r in Rapports.Where(x=>x.Etat==Statut.EnAttente)){
                GarderLocal(r); r.Note="Mise en attente annulée à la désactivation de l’envoi.";
            }
        }
        internal int Integrer(IEnumerable<Trace> traces,Machine m,DateTime maintenant)
        {
            if(SuiviSuspendu)return 0;
            var vus=new HashSet<string>(Connus,StringComparer.OrdinalIgnoreCase);
            int modifications=0;
            var preuves=traces.Where(s=>s.Quand<=maintenant.AddMinutes(2)).OrderBy(s=>s.Quand).ToArray();
            var lot=preuves.Where(s=>s.Quand>=RepriseSuivi).ToArray();
            // Le dossier WER et le journal peuvent arriver dans le même lot, dans les deux ordres.
            var aliasParCle=preuves.Where(s=>s.Alias!="").ToLookup(s=>s.Cle,s=>s.Alias,StringComparer.OrdinalIgnoreCase);
            foreach(var t in lot.Where(s=>s.Alias=="")){
                var candidats=aliasParCle[t.Cle].Distinct(StringComparer.OrdinalIgnoreCase).Take(2).ToArray();
                if(candidats.Length==1)t.Alias=candidats[0];
            }
            // Une publication différée de WER peut révéler le fichier d'un signal déjà connu.
            // Apprendre d'abord cet alias évite que l'ordre de la lecture change le résultat.
            foreach(var t in preuves.Where(s=>s.Alias!="" && vus.Contains(s.Cle))){
                if(vus.Add(t.Alias)){Connus.Add(t.Alias);modifications++;}
                var correspondance=Rapports.FirstOrDefault(r=>r.Signaux.Contains(t.Cle));
                if(correspondance!=null && correspondance.Etat==Statut.EnAttente &&
                    (t.Quand<Seuil || !t.Eligible || Rapports.Any(x=>x!=correspondance && x.Signaux.Contains(t.Alias)))){
                    GarderLocal(correspondance);
                    modifications++;
                }
                if(correspondance!=null && !correspondance.Signaux.Contains(t.Alias)){
                    correspondance.Signaux.Add(t.Alias);
                    modifications++;
                }
            }
            // Even when a later WER entry is in this same batch, an earlier
            // timestamp must win over the queue-directory publication time.
            var exclus=new HashSet<string>(preuves.Where(t=>t.Quand<Seuil)
                .SelectMany(t=>new[]{t.Cle,t.Alias}).Where(c=>c!=""),StringComparer.OrdinalIgnoreCase);
            foreach(var t in lot)
            {
                bool connu=vus.Contains(t.Cle) || (t.Alias!="" && vus.Contains(t.Alias));
                if(t.Alias!="" && t.Alias!=t.Cle && vus.Add(t.Alias)){Connus.Add(t.Alias);modifications++;}
                if(!vus.Add(t.Cle))continue;
                Connus.Add(t.Cle);
                modifications++;
                if(connu){
                    var correspondance=Rapports.FirstOrDefault(x=>x.Signaux.Contains(t.Alias));
                    if(correspondance!=null && !correspondance.Signaux.Contains(t.Cle))correspondance.Signaux.Add(t.Cle);
                    continue;
                }
                if(t.Quand<maintenant.AddDays(-30))continue;
                bool avant=exclus.Contains(t.Cle) || exclus.Contains(t.Alias) || t.Quand<Seuil || t.Quand<maintenant.AddHours(-48);
                // Fusionner différentes sources d'un même incident, conserver deux identifiants 141 distincts.
                var r=Rapports.Where(x=>(x.Etat==Statut.Historique)==avant && !x.Sources.Contains(t.Source)
                    && x.Quand>=RepriseSuivi && (avant || x.Quand>=Seuil) && x.Eligible==t.Eligible
                    && !(x.Etat==Statut.Local && x.CodeNote=="localNote")
                    && (t.Eligible || x.Familles.Contains(t.Famille))
                    && (t.Famille!="arret" || !x.Familles.Contains("arret") || x.Sources.Any(s=>s.EndsWith(t.Source.Split(' ').Last())))
                    && Math.Abs((t.Quand-x.Quand).TotalSeconds)<=(t.Famille=="arret"&&x.Familles.Contains("arret")?240:75)
                    && (x.Application==""||t.Application==""||x.Application==t.Application))
                    .OrderBy(x=>Math.Abs((t.Quand-x.Quand).TotalSeconds)).FirstOrDefault();
                if(r!=null && (r.Tentative!=default || r.Etat==Statut.AVerifier)){
                    // Never amend the submitted text or silently discard a new source.
                    var supplement=new Rapport{Quand=t.Quand};
                    supplement.Ajouter(t);
                    GarderLocal(supplement);
                    Rapports.Add(supplement);
                    continue;
                }
                if(r==null)
                {
                    r=new Rapport{Quand=t.Quand,Etat=avant?Statut.Historique:Statut.Local};
                    if(!avant){r.Carte=m.Carte;r.Pilote=m.Pilote;r.Windows=m.Windows;}
                    Rapports.Add(r);
                }
                r.Ajouter(t);
                if(avant)r.Note="Événement antérieur à la surveillance ou trop ancien. Aucun envoi.";
                else if(!r.Eligible)r.Note=t.Famille switch{
                    "chipset"=>"Rapport local. Utilise la catégorie chipset du formulaire AMD après vérification.",
                    "ryzen"=>"Rapport local. Vérifie la version dans la catégorie Ryzen Master du formulaire AMD.",
                    "installation"=>"Rapport local. Vérifie le produit concerné avant tout envoi manuel.",
                    "processeur" or "materiel"=>"Rapport local. Une erreur matérielle ne prouve pas une défaillance du pilote.",
                    _=>"Diagnostic à vérifier. Aucun envoi automatique."
                };
                else if(!Automatique)r.Note="Envoi automatique désactivé lors de la détection.";
                else if(r.Etat==Statut.Local)
                {
                    r.Etat=Statut.EnAttente;
                    r.ProchainEssai=maintenant.AddSeconds(35);
                    r.Note="Regroupement des événements Windows en cours.";
                }
            }
            if(modifications>0)
            {
                Rapports=Rapports.OrderByDescending(r=>r.Quand).Where((r,i)=>i<200 || r.Etat==Statut.EnAttente).ToList();
                if(Connus.Count>8192) Connus.RemoveRange(0,Connus.Count-8192);
            }
            return modifications;
        }

        public Rapport Suivant(DateTime maintenant)
        {
            if(SuiviSuspendu || !Automatique)return null;
            var prochain=Rapports.Where(r=>r.Etat==Statut.EnAttente && r.Eligible && r.Tentative==default && r.Quand>=Seuil && r.ProchainEssai<=maintenant)
                .OrderBy(r=>r.Quand).FirstOrDefault();
            if(prochain==null || Rapports.Any(r=>r.Tentative>maintenant.AddMinutes(-1)))return null;
            return prochain;
        }
        public bool PeutConfier(Rapport r)=>!SuiviSuspendu && Automatique && r!=null && r.Eligible && r.Quand>=Seuil &&
            r.Etat==Statut.Demande && r.Tentative!=default && Rapports.Contains(r);
        public void Marquer(Rapport r,DateTime maintenant)
        {
            if(SuiviSuspendu || !Automatique || !Rapports.Contains(r) || !r.Eligible || r.Quand<Seuil || r.Quand<maintenant.AddHours(-48)
                || r.Etat!=Statut.EnAttente || r.Tentative!=default)throw new InvalidOperationException("Rapport exclu de l’envoi.");
            r.Tentative=maintenant;
            r.Etat=Statut.Demande;
            r.CodeNote="";
            r.Note="Commande d’envoi préparée. Réception non confirmée. Aucune répétition automatique.";
        }
        public void Reporter(Rapport r,DateTime instant,string explication,bool reessayer)
        {
            if(r.Etat!=Statut.EnAttente)return;
            r.Essais++;
            r.CodeNote="";
            r.Etat=reessayer && r.Essais<4 ? Statut.EnAttente:Statut.AVerifier;
            r.Note=explication+(r.Etat==Statut.EnAttente?" Nouvel essai prévu avant tout clic d’envoi.":" Le rapport reste disponible ici.");
            r.ProchainEssai=instant.AddSeconds(r.Essais==1?60:r.Essais==2?180:600);
        }
    }

    internal sealed class DejaReserve : InvalidOperationException
    {
        public DejaReserve():base("Une tentative existe déjà pour cet incident. Aucun renvoi."){}
    }

    internal sealed class Stockage
    {
        public static readonly string Dossier=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SentinelleRadeon");
        public readonly string Fichier;
        static readonly XmlSerializer Xml=new(typeof(Registre));
        public Stockage(string dossier=null){Fichier=Path.Combine(dossier??Dossier,"suivi.xml");}
        // Hors du XML, pour qu'une restauration d'une ancienne sauvegarde ne relance pas un envoi.
        internal IEnumerable<string> Marqueurs(Rapport r)
        {
            using var sha=SHA256.Create();
            foreach(var cle in r.Signaux.Concat(new[]{"FICHE-"+r.Id}).Distinct(StringComparer.OrdinalIgnoreCase)){
                var empreinte=sha.ComputeHash(Encoding.UTF8.GetBytes(cle.ToUpperInvariant()));
                yield return Path.Combine(Path.GetDirectoryName(Fichier),"tentatives",BitConverter.ToString(empreinte).Replace("-","")+".lock");
            }
        }
        public bool DejaTente(Rapport r)=>Marqueurs(r).Any(File.Exists);
        public void Reserver(Rapport r)
        {
            if(DejaTente(r))throw new DejaReserve();
            foreach(string nom in Marqueurs(r)){
                Directory.CreateDirectory(Path.GetDirectoryName(nom));
                try {
                    using var fs=new FileStream(nom,FileMode.CreateNew,FileAccess.Write,FileShare.Read);
                    fs.WriteByte(1);
                    fs.Flush(true);
                }catch(IOException) when(File.Exists(nom)){throw new DejaReserve();}
            }
        }
        string Blocage=>Fichier+".hold";
        public Registre ChargerOuCreer(DateTime maintenant)
        {
            try {return Charger()??Registre.Neuf(maintenant,false);}
            catch(Exception e) when(e is InvalidDataException || e is InvalidOperationException && e.InnerException is System.Xml.XmlException or FormatException or OverflowException){
                // Keep the damaged original and the independent attempt ledger intact.
                File.Move(Fichier,Fichier+"."+Guid.NewGuid().ToString("N")+".bak");
                var secours=Registre.Neuf(maintenant,false);
                secours.Suspendre(true,maintenant);
                secours.Recuperation=true;
                Sauver(secours);
                return secours;
            }
        }
        public Registre Charger()
        {
            if(!File.Exists(Fichier))return null;
            using var f=File.OpenRead(Fichier);
            var r=(Registre)Xml.Deserialize(f);
            if(r.Debut==default || r.Rapports==null || r.Connus==null ||
               r.Rapports.Any(x=>x==null || x.Sources==null || x.Familles==null || x.Signaux==null))
                throw new InvalidDataException("Le fichier de suivi est incomplet.");
            bool incertain=File.Exists(Blocage);
            foreach(var fiche in r.Rapports.Where(x=>x.Etat==Statut.EnAttente)){
                if(incertain || r.VersionFile==0 || fiche.Quand<r.Seuil || r.SuiviSuspendu ||
                   !r.Automatique || fiche.CodeNote=="localNote")Registre.GarderLocal(fiche);
            }
            r.VersionFile=1;
            if(incertain){
                r.Automatique=false;
                r.SuiviSuspendu=true;
                r.Recuperation=true;
            }
            return r;
        }
        public void Sauver(Registre r)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Fichier));
            // Record an interrupted revocation independently before rewriting the XML.
            if((!r.Automatique || r.SuiviSuspendu) && File.Exists(Fichier)){
                using var garde=new FileStream(Blocage,FileMode.Create,FileAccess.Write,FileShare.None);
                garde.WriteByte(1);
                garde.Flush(true);
            }
            string temp=Fichier+".tmp";
            using(var f=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None))
            {
                Xml.Serialize(f,r);
                f.Flush(true);
            }
            if(File.Exists(Fichier))File.Replace(temp,Fichier,null);else File.Move(temp,Fichier);
            if(File.Exists(Blocage))File.Delete(Blocage);
        }
    }
}
