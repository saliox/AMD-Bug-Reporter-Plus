<p align="center">
  <img src="docs/icone.png" width="82" height="82" alt="">
</p>

<h1 align="center">Sentinelle</h1>
<p align="center"><strong>Comprendre un plantage AMD et préparer un rapport sans fouiller les journaux Windows.</strong></p>
<p align="center">Windows x64 &nbsp;·&nbsp; Interface en français &nbsp;·&nbsp; Gratuit &nbsp;·&nbsp; Sans compte</p>

<p align="center">
  <a href="https://github.com/saliox/Sentinelle/releases/latest/download/Sentinelle-Windows-x64.zip"><strong>Télécharger Sentinelle pour Windows</strong></a>
  &nbsp; · &nbsp; <a href="https://github.com/saliox/Sentinelle/releases/latest">Notes de version</a>
  &nbsp; · &nbsp; <a href="docs/audit.md">Couverture des tests</a>
  &nbsp; · &nbsp; <a href="LICENSE">Licence</a>
</p>

---

Un jeu se ferme, l’écran se fige, puis l’image revient. Windows peut enregistrer plusieurs événements pour cette seule panne. **Sentinelle rapproche les traces liées à AMD, explique ce qu’elles indiquent et prépare un texte à transmettre.**

Le suivi commence en local. Tu peux examiner une fiche, copier le rapport ou activer l’envoi automatique pour les prochains incidents Radeon admissibles.

![Historique de cinq incidents fictifs et détail du délai GPU 0x141](docs/tableau.png)

*Captures de la véritable interface alimentée uniquement par des exemples fictifs.*

## Démarrer en trois étapes

1. **Télécharge** [l’archive Windows x64](https://github.com/saliox/Sentinelle/releases/latest/download/Sentinelle-Windows-x64.zip) et extrais-la dans le dossier de ton choix. Pour une mise à jour, quitte d’abord la version précédente depuis son icône près de l’horloge.
2. **Lance** `Sentinelle.exe` sous Windows 10 ou 11 x64 avec .NET Framework 4.8. Aucune installation de service. L’exécutable de cette version n’est pas signé. L’empreinte SHA-256 est disponible sur la [page de téléchargement](https://github.com/saliox/Sentinelle/releases/latest).
3. **Sélectionne un incident** pour retrouver son heure, son code, les indices disponibles et son statut. Utilise **Copier le rapport** pour relire le texte avant un envoi manuel.

> [!IMPORTANT]
> Sur un nouveau profil, **Envoi automatique à AMD** et **Lancer avec Windows** sont décochés. Les préférences précédemment enregistrées sont conservées. Les rapports automatiques nécessitent une version compatible de l’[outil officiel AMD](https://www.amd.com/en/resources/support-articles/faqs/AMDBRT.html), installé séparément.

## Quels incidents apparaissent ?

| Famille | Exemples interprétés | Traitement |
| --- | --- | --- |
| Graphiques Radeon | Délais 0x117, 0x141, application bloquée 0x142, échecs 0x187 et 0x1B0, récupération 4101 | Envoi possible avec attribution suffisante |
| Logiciels et pilotes Radeon | Plantage d’Adrenalin, blocage ou module graphique AMD reconnu, échec d’un service graphique AMD | Envoi possible |
| Arrêt de Windows | Codes graphiques 0xB4, 0x10E, 0x113, 0x116, 0x119, 0x187 et 0xEA avec indice de pilote AMD | Envoi possible selon les indices |
| Écran noir et diagnostics | 0x1A8, 0x1B8, 0x21C8, 0x193 ou code non répertorié citant un pilote graphique AMD | Fiche locale à vérifier |
| Processeur AMD, Ryzen Master et PCI Express | Événements matériels WHEA ciblés, blocages et services Ryzen Master | Fiche locale à vérifier |
| Chipset et installation | Services de plateforme AMD, échec MSI identifié, échec de démarrage d’une carte graphique AMD | Fiche locale à vérifier |

Un jeu qui plante sans module AMD identifié, un arrêt brutal sans code exploitable et les incidents identifiés comme Intel ou NVIDIA ne déclenchent pas de signalement. Sur une configuration graphique mixte, une simple erreur vidéo générique ne suffit pas. Sur une machine où seules des cartes AMD sont actives, les codes graphiques reconnus peuvent être retenus. Cette attribution ne prouve pas la cause du crash.

### Pourquoi certaines fiches restent-elles locales ?

![Filtre CPU et chipset, rapport local pour un échec d’installation fictif](docs/diagnostic.png)

Un problème du chipset exige une catégorie différente de celle d’un pilote Radeon. **Copier le rapport** prépare le texte, puis **Ouvrir l’outil AMD** permet de choisir le bon produit. Pour le chipset, [AMD demande des étapes de reproduction et un journal d’installation](https://www.amd.com/en/resources/support-articles/faqs/CHIPSET-INSTALL.html). Tu gardes la main sur ce que tu joins.

## Utilisation quotidienne

| Réglage | Effet |
| --- | --- |
| **Afficher dans la barre des tâches** | Activé par défaut. La croix réduit la fenêtre. Décoche cette case pour la masquer et ne garder que l’icône près de l’horloge. |
| **Lancer avec Windows** | Démarre la surveillance à l’ouverture de session. Le réglage est indépendant de l’envoi. |
| **Envoi automatique à AMD** | Demande une confirmation lors de l’activation. Les prochains rapports admissibles peuvent ensuite partir sans autre intervention. |
| **Quitter** | Arrête la surveillance. Le clic droit sur l’icône près de l’horloge donne aussi accès aux réglages et à la licence. |

### Comment un envoi est suivi

Sentinelle attend environ 35 secondes pour regrouper les événements complémentaires. Elle vérifie la configuration et la signature du programme AMD, contrôle les champs puis réserve une tentative sur disque. Un formulaire modifié ou une catégorie inconnue peut bloquer l’automatisation.

- **Envoi confirmé** signifie qu’un message explicite de réussite a été reconnu dans l’outil AMD.
- **Non confirmé** signifie que le logiciel ne dispose pas d’une preuve de réussite. Une fenêtre fermée ou un simple remerciement ne suffisent pas.
- **À vérifier** ou **Échec signalé** indique qu’une intervention peut être nécessaire. Vérifie le détail avant tout envoi manuel.

Une fois la tentative réservée, Sentinelle bloque les renvois automatiques pour cet incident. Une interruption peut donc laisser un rapport non transmis. Le logiciel ne connaît pas les envois manuels antérieurs et ne consulte pas les serveurs d’AMD pour vérifier la réception.

## Données et limites

- Le suivi, les préférences et les marqueurs de tentative restent dans `%LOCALAPPDATA%\SentinelleRadeon`. Effacer ce dossier supprime l’historique et la protection locale contre les doublons.
- Lors de l’envoi, le texte peut mentionner l’heure, l’application ou le jeu reconnu au premier plan, le module, le code d’erreur, la carte, le pilote et Windows. Sentinelle n’ajoute ni adresse électronique, ni lien, ni capture, ni pièce jointe.
- **AMD ajoute ses propres informations matérielles et logicielles.** Consulte la [politique de confidentialité d’AMD](https://www.amd.com/fr/legal/privacy.html) avant activation. Décoche l’option pour arrêter les prochains envois.
- Un gel total sans trace exploitable, un journal indisponible ou une évolution du formulaire peuvent empêcher la détection ou l’envoi. Le remplissage automatique cible les formulaires compatibles en français et en anglais.

## Compiler et tester

Avec un SDK .NET x64 récent prenant en charge C# 10 et .NET Framework 4.8, exécute ces commandes dans PowerShell depuis la racine du dépôt.

```powershell
.\Construire.ps1
.\Construire.ps1 -Tests
.\bin\Verifier.exe
```

Le programme est généré dans `bin\Sentinelle.exe`. Les tests utilisent des événements fictifs et une maquette locale. Pour reproduire les captures du README, exécute `.\bin\Verifier.exe --captures`. Consulte le [compte rendu des vérifications](docs/audit.md).

## Signaler un problème

[Ouvre une issue](https://github.com/saliox/Sentinelle/issues) avec la version de Sentinelle, le code d’événement, les étapes et le résultat attendu. Le dépôt est public. N’y joins pas les identifiants personnels, journaux, fichiers mémoire, rapports AMD et captures contenant ta configuration.

## Licence et indépendance

La [licence Sentinelle de diffusion gratuite 1.0](LICENSE) autorise l’utilisation personnelle et professionnelle, la modification et le partage gratuit sous les mêmes conditions. **La revente est interdite**, y compris après renommage ou modification. Le code est consultable sous une licence personnalisée.

Sentinelle est un projet indépendant sans affiliation ni approbation d’AMD. Aucun logiciel AMD n’est fourni dans ce dépôt. AMD et Radeon sont des marques commerciales d’Advanced Micro Devices, Inc. Windows est une marque commerciale de Microsoft Corporation.
