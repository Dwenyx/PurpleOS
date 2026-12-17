# PurpleOS – personnalise ton Windows, façon iPhone

PurpleOS transforme l'apparence de Windows en quelques clics, avec une interface inspirée d'iOS
(barre latérale comme les Réglages de l'iPad, interrupteurs verts, effet verre, notifications en « Dynamic Island »).
Tout ce qu'PurpleOS change est **sauvegardé avant** et **réversible** en un clic.

## Installation

1. Télécharge **`PurpleOS-Setup.exe`** et lance-le.
   Windows peut afficher « Windows a protégé votre ordinateur » (l'app n'est pas encore signée) :
   clique **Informations complémentaires**, puis **Exécuter quand même**.
2. Le logo s'anime au centre de l'écran, puis l'installateur s'ouvre. Clique **Installer**.
   Pas besoin des droits administrateur : PurpleOS s'installe dans `%LOCALAPPDATA%\Programs\PurpleOS`.
3. Clique **Ouvrir PurpleOS**. Tu peux ensuite supprimer `PurpleOS-Setup.exe`.

Mise à jour : lance une nouvelle version de `PurpleOS-Setup.exe` (ou Réglages de PurpleOS › Rechercher).
Désinstallation : Paramètres Windows › Applications › PurpleOS (propose de remettre Windows comme avant).

## L'app

- **Accueil** : grande horloge façon écran de verrouillage, et 4 **styles en un clic** :
  iOS Clair, iOS Sombre, Minimal, Performance (mode, couleur, fond d'écran et barre des tâches d'un coup).
- **Apparence** : mode clair / sombre avec aperçus, 11 couleurs d'accent iOS (Windows ET PurpleOS changent de couleur),
  transparence, couleur sur la barre des tâches et les barres de titre.
- **Fond d'écran** : 8 dégradés lumineux (Aube, Lagon, Lavande, Menthe, Corail, Nuit, Aurore, Graphite)
  dessinés à la taille exacte de ton écran, ou ta propre image.
- **Barre des tâches** : icônes centrées façon Dock, recherche / Vue des tâches / Widgets / Copilot masquables,
  masquage automatique, secondes dans l'horloge, « Fin de tâche » au clic droit, menu Démarrer sans recommandations ni pubs.
- **Explorateur** : extensions, fichiers cachés, mode compact, ouverture sur « Ce PC », menu clic droit complet.
- **Performances** : mode d'alimentation, menus instantanés, démarrage sans attente, apps en arrière-plan,
  mode Jeu, enregistrement Xbox coupé, souris sans accélération, nettoyage des fichiers temporaires et de la corbeille.
- **Confidentialité** : pubs et « suggestions » de Windows, apps installées sans demander, identifiant de publicité.
- **Bibliothèque** (le système de téléchargement) : une vitrine façon App Store avec 23 apps triées
  (Style, Productivité, Essentiels). Bouton **OBTENIR** → anneau de progression → **INSTALLÉ**.
  Les apps viennent de leurs éditeurs officiels via winget, le gestionnaire d'apps intégré à Windows.
  Exemples : TranslucentTB, Windhawk, Lively Wallpaper, Seelen UI, Rainmeter, Flow Launcher (Spotlight), QuickLook, PowerToys…
- **Réglages de PurpleOS** : thème (Auto / Clair / Sombre), effet verre, animations, **Tout restaurer**, mises à jour, journal.

## Sécurité

- PurpleOS ne modifie que les réglages de ton compte (registre `HKCU`) : jamais de droits administrateur, rien dans le système.
- Avant de toucher à un réglage, PurpleOS enregistre sa valeur d'origine dans `%LOCALAPPDATA%\PurpleOS\sauvegarde-windows.json`.
  **Tout restaurer** remet chaque valeur, le fond d'écran et le mode d'alimentation exactement comme avant.
- Certains réglages (masquage auto de la barre, menu clic droit) demandent de redémarrer l'Explorateur : PurpleOS te le propose.
- Journal en cas de souci : `%LOCALAPPDATA%\PurpleOS\log.txt` (Réglages de PurpleOS › Ouvrir le journal).

## Code source

C# / .NET 8 WPF, même architecture que Clipr (l'app est son propre installateur, mises à jour via GitHub Releases).

- `Core/` : réglages Windows (`Tweaks.cs`), sauvegarde/restauration (`Reg.cs`), couleur d'accent, fonds d'écran,
  catalogue et téléchargements winget, installateur, mises à jour.
- `UI/` : thème iOS clair/sombre, styles (interrupteur, boutons capsule), fenêtre principale, pages, installateur, écran de démarrage.

Compiler : `./build.sh` (produit `dist/PurpleOS-Setup.exe`, fonctionne aussi sous Linux avec le SDK .NET 8 de Microsoft).
Publier une version : change `<Version>` dans `PurpleOS.csproj`, puis pousse un tag `vX.Y.Z` : le workflow GitHub
compile et publie `PurpleOS-Setup.exe`, et chaque PurpleOS installé propose la mise à jour (dépôt attendu : `Dwenyx/PurpleOS`).
