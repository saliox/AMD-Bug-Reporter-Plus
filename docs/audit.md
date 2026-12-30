# Vérifications de Sentinelle 1.3.0

Cette version a passé **225 contrôles locaux** sous Windows x64, dont 10 contrôles sur la fenêtre et 215 sur la logique du programme et les dialogues de test. Les événements et les échanges simulés ne contiennent aucun rapport d’utilisateur.

## Ce qui a changé

| Point vérifié | Comportement retenu |
| --- | --- |
| Changement de consentement | Un ancien incident local ne peut plus absorber un incident survenu après l’activation. Un dernier contrôle précède l’action sur le bouton d’envoi. |
| Plusieurs cartes graphiques | Une erreur vidéo indéterminée est écartée sur une configuration mixte. Les traces identifiant un pilote graphique concurrent sont écartées. |
| Diagnostics rapprochés | Les diagnostics réservés au suivi local restent séparés des rapports admissibles. Deux fichiers distincts créés dans la même minute restent distinguables. |
| Réédition par Windows | L’identifiant WER et, quand il est disponible, le nom daté du fichier de diagnostic sont rapprochés. Une réservation conservée sur disque bloque une deuxième tentative. |
| Réponse du formulaire | Le suivi observe aussi les dialogues séparés. Un refus, une fermeture, une ancienne confirmation ou un remerciement seul ne valident pas un nouvel envoi. |
| Fenêtre | Les tests couvrent la barre des tâches, la restauration, le masquage, les filtres, une liste vide et la mémorisation du choix. |

## Périmètre du détecteur

| Source | Condition |
| --- | --- |
| Windows Error Reporting 1001, LiveKernelEvent | 0x117, 0x141, 0x142, 0x187 et 0x1B0 avec contexte Radeon. Les codes 0x193, 0x1A8, 0x1B8 et 0x21C8 restent locaux. D’autres codes exigent une référence explicite au pilote AMD. |
| Display 4101 | Nom de pilote Radeon reconnu. |
| Application Error 1000, Application Hang 1002, WER | Application ou module AMD reconnu. Les événements WER comprennent APPCRASH, BEX, BEX64 et certains AppHang. |
| Kernel-Power 41, BugCheck 1001 et WER BlueScreen | Arrêt graphique compatible avec le contexte Radeon. Un simple arrêt brutal, un code matériel générique ou un blocage de pilote sans attribution sont insuffisants. |
| WHEA-Logger 17, 18 et 19 | Périphérique PCI Express AMD explicite ou processeur AMD avec indicateurs de cœur et source d’erreur correspondante. Ces diagnostics restent locaux. |
| Service Control Manager | Événements 7000, 7001, 7023, 7024, 7031 et 7034 concernant une liste ciblée de services AMD. Les services de plateforme et Ryzen Master restent locaux. |
| MsiInstaller 11708 et Kernel-PnP 411 | Produit AMD reconnu ou identifiant de fabricant AMD avec classe d’affichage. La fiche locale exclut l’identifiant matériel. |

Les événements de l’installation sont ceux que Windows a journalisés. Sentinelle ne lit pas les journaux privés des installateurs. Les codes constructeur 0xA1000001 et 0xA2000002 ne sont pris en compte qu’avec une référence au diagnostic AMD correspondant. Le logiciel ne prétend pas interpréter la cause interne de ces codes.

## Limites des vérifications

Le banc reproduit les fenêtres du formulaire et exclut la commande d’envoi réelle à la compilation. Il ne valide ni le service distant, ni les différentes versions du pilote, ni toutes les combinaisons CPU et GPU. Aucun plantage matériel n’a été provoqué. La réception par AMD ne peut pas être garantie.

Si la signature du logiciel AMD, un champ ou le contenu du formulaire ne peut pas être vérifié, l’automatisation s’interrompt. Le délai d’observation est d’environ 110 secondes. La réservation intervient avant le clic et reste bloquante même si le programme s’arrête pendant l’opération.

## Reproduire les tests

Depuis la racine du dépôt, sous PowerShell avec .NET Framework 4.8 et un SDK .NET x64 compatible C# 10.

```powershell
.\Construire.ps1 -Tests
.\bin\Verifier.exe --captures
```

Le rendu des captures utilise directement les contrôles de la fenêtre sur une fiche de démonstration. Les tests ne photographient pas le bureau.

## Documentation de référence

Microsoft répertorie les [diagnostics du noyau en fonctionnement](https://learn.microsoft.com/en-us/windows-hardware/drivers/debugger/kernel-live-dump-code-reference) et les [codes d’arrêt Windows](https://learn.microsoft.com/en-us/windows-hardware/drivers/debugger/bug-check-code-reference2). AMD décrit le [formulaire officiel](https://www.amd.com/en/resources/support-articles/faqs/AMDBRT.html) et les [informations spécifiques aux pilotes de chipset](https://www.amd.com/en/resources/support-articles/faqs/CHIPSET-INSTALL.html).
