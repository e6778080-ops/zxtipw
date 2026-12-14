# Granny: Legacy — build IPA sur GitHub (Windows → macOS → iPhone)

Un IPA ne peut **pas** être compilé sous Windows : il faut Unity + Xcode sur macOS.
Le workflow `.github/workflows/ios.yml` fait tout sur un runner macOS GitHub :

1. récupère le projet (dépôt privé) ;
2. restaure les gros assets (textures/meshes/audio, 1,4 Go) depuis la release
   `assets-v1.0.1` du même dépôt, avec le token du workflow ;
3. Unity génère le projet Xcode iOS (IL2CPP) ;
4. `xcodebuild` compile l'application sans signature ;
5. l'artefact **`GrannyLegacy-unsigned-ipa`** est téléchargeable dans l'onglet
   *Actions* du dépôt.

L'IPA produit n'est **pas signé** (aucun compte Apple n'est fourni au runner).
Il s'installe ensuite avec **Sideloadly** ou **AltStore** et ton identifiant Apple,
comme n'importe quel IPA non signé.

---

## Le dépôt

- URL : `https://github.com/latrik238-dot/granny-legacy` (**privé**)
- Branche : `main`
- Secrets déjà configurés : **`UNITY_LICENSE`** (licence Unity Personal de ce PC)
- Les dossiers `Assets/Texture2D`, `Assets/Mesh`, `Assets/AudioClip` (1,6 Go)
  ne sont pas dans Git : ils sont dans la release **`assets-v1.0.1`**.
- `Library/`, `Temp/`, `Logs/`, `UserSettings/`, `build/` sont ignorés.

> Le runner GitHub est gratuit pour les dépôts **publics**. Ce dépôt étant
> **privé**, chaque build macOS consomme des minutes facturées ×10
> (un build de ~45 min ≈ 450 minutes). Le quota gratuit est d'environ
> 2 000 minutes/mois, soit ~4 builds.

---

## Ce qui a été ajouté au jeu

### Contrôles tactiles (uniquement sur mobile)
- **Joystick** en bas à gauche pour se déplacer.
- **Vue** : glisser sur la moitié droite de l'écran pour tourner la caméra.
- **Main** en haut à droite : prendre un objet / interagir (touche E).
- **TAP TO DROP by latrik** en bas : jeter l'objet.
- **TIR** : tirer.
- **F** : se libérer d'un piège / démarrer la voiture.
- **R** : entrer/sortir d'une cachette (lit, voiture, cercueil).
- **C** : s'accroupir.
- **II** en haut à gauche : pause.

Sur Windows, ces boutons n'apparaissent pas (clavier/souris inchangés).
Pour les tester sur PC : lancer l'exe avec l'argument `-touchui`.

### Autres modifications
- 10 000 pièces par défaut.
- « Dark option » dans les réglages.
- « General » remplacé par « by latrik ».
- « (Space) to drop » remplacé par « Tap to drop by latrik ».

---

## Relancer un build

1. Onglet **Actions** du dépôt.
2. Workflow **Build iOS IPA (unsigned)** → **Run workflow** → branche `main`.
3. Attendre 30 à 60 min (import des 1,6 Go + IL2CPP + Xcode).
4. Ouvrir le run terminé → **Artifacts** → télécharger
   `GrannyLegacy-unsigned-ipa`, puis le dézipper : `GrannyLegacy-unsigned.ipa`.

Le build se relance aussi automatiquement à chaque `git push` sur `main`.

### Mettre à jour le jeu (depuis ce PC)

Les commandes sont faites avec le Git portable installé dans
`C:\Users\EZ-Store\Tools\git` (déjà ajouté au PATH utilisateur) :

```powershell
cd "C:\Users\EZ-Store\Downloads\GrannyLegacy-Decompile-master"
git add -A
git commit -m "description du changement"
git push
```

Si les assets lourds changent, recréer le ZIP et remplacer l'asset de la release
`assets-v1.0.1` (`gh release upload assets-v1.0.1 <fichier.zip> --clobber`).

---

## Installer l'IPA sur l'iPhone

### Sideloadly (Windows, le plus simple)
1. Télécharger Sideloadly : https://sideloadly.io/
2. Brancher l'iPhone en USB, faire confiance à l'ordinateur.
3. Glisser `GrannyLegacy-unsigned.ipa` dans Sideloadly.
4. Saisir son **identifiant Apple** (un compte gratuit suffit).
5. Cliquer *Start* ; Sideloadly signe l'app avec un certificat de développement.
6. Sur l'iPhone : *Réglages → Général → VPN et gestion de l'appareil* →
   faire confiance au profil développeur.
7. iOS 16+ : activer **Mode développeur**
   (*Réglages → Confidentialité et sécurité → Mode développeur*), puis redémarrer.

> Compte Apple gratuit : l'application expire au bout de **7 jours** et il faut
> la re-signer avec Sideloadly. Un compte développeur payant permet 1 an.
> L'iPhone doit être en iOS 15 ou plus et en 64 bits.

### AltStore / SideStore
Même principe : l'IPA non signé est re-signé avec l'identifiant Apple sur l'iPhone
ou via AltServer sur le PC.

---

## Détails techniques

- **Bundle ID** : `com.latrik.grannylegacy` (défini par `BuildiOS.ApplySettings`).
  Sideloadly peut le modifier si besoin ; un compte gratuit doit utiliser un
  bundle ID unique.
- **Version Unity** : lue automatiquement depuis `ProjectSettings/ProjectVersion.txt`
  (6000.6.11f1). Runner `macos-15` (Xcode 16).
- **Scènes** : `Menu`, `Scene`, `EndScene`.
- **IL2CPP** : backend iOS, stripping *Minimal*, `Assets/link.xml` conserve les
  scripts décompilés.
- **Orientation** : paysage gauche/droite uniquement.
- **Cible** : iOS 15.0+, iPhone + iPad.

### Si le workflow échoue
- **Licence / activation** : le secret `UNITY_LICENSE` doit contenir tout le XML
  de `C:\ProgramData\Unity\Unity_lic.ulf`. En cas d'échec, ajouter aussi les
  secrets `UNITY_EMAIL` et `UNITY_PASSWORD` du compte Unity.
- **Assets manquants** : vérifier que la release `assets-v1.0.1` contient bien
  `GrannyLegacyDecompile-v1.0.1-Assets.zip` et qu'elle est publiée (pas draft).
- **`Unity-iPhone.xcodeproj` introuvable** : consulter le log de l'étape
  *Build Unity iOS project*.
- **Signature** : l'IPA est volontairement non signé ; l'erreur d'installation
  « Unable to Install » vient de la signature, pas du build. Re-signer avec
  Sideloadly.
