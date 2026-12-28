# Maou-Sama

Un jeu de combat de boss en 2D (Unity 6) : **le héros affronte le Roi Démon, et le Roi Démon apprend du joueur.**

Chaque fois que le héros le terrasse, le combat recommence. Le Roi Démon s'est relevé, et il a **étudié la façon de jouer** du joueur. Il s'est entraîné sur ses actions, et il anticipe de mieux en mieux ses coups, ses dashs et ses sorts.

> L'idée du boss qui apprend à chaque combat s'inspire du principe de *The Dark Queen of Mortholme*. Ici, les rôles sont inversés : on joue le héros, et c'est le boss qui apprend. L'univers, les personnages et les graphismes sont propres à ce projet.

---

## Jouer

1. Ouvrir le projet avec **Unity 6000.3** et la scène `Assets/_Project/Scenes/Arene` (ou utiliser le menu **Maou-Sama > Construire l'arène**).
2. **Play**, puis cliquer dans la vue Game.

| Touche | Action |
|---|---|
| `Q` / `A` / `D` ou ← → | Se déplacer (claviers AZERTY et QWERTY) |
| `J` | **Coup** : rapide, courte portée |
| `K` | **Dash** : fonce de 4 m, **invincible** (traverse le boss et ses sorts) |
| `L` | **Sort** : projectile **imparable** |
| `F1` | Afficher / masquer ce que le Roi Démon prévoit |
| `F8` | Effacer la mémoire du Roi Démon (il oublie tout de vous) |

La manette marche aussi (stick, X / A / Y).

Le **Roi Démon** a trois actions : un **coup** (préparation visible en orange), un **sort** (préparation violette) et une **parade** (il devient doré). La parade bloque le coup et le dash, mais pas le sort, et elle étourdit le héros. Toutes les actions ont un temps de recharge.

**Le menu Maou-Sama** sert aussi aux démos : « Démo : bot Équilibré / Bourrin / Mage / Étrange ». Un bot joue alors le héros, et on regarde le Roi Démon s'adapter. En démo, la mémoire du Roi Démon n'est pas sauvegardée. « Jouer » redonne la main au joueur.

---

## Comment le Roi Démon apprend

| Étape | Ce qui se passe |
|---|---|
| **Observer** (U3) | Pendant le combat, le jeu note la **situation** (27 nombres : distance, PV, recharges, ce que fait le boss, sort qui arrive…) et **l'action du joueur** (attendre, gauche, droite, coup, dash, sort). |
| **Prédire** (U4) | Un réseau de neurones **27 → 32 → 6** (moteur NeuralNet, écrit à la main) donne à chaque instant la probabilité de chaque action du joueur. |
| **Décider** (U5) | Le Roi Démon calcule l'intérêt de chacune de ses actions face à cette prédiction. Il pare si un coup arrive, frappe si le joueur incante, lance un sort s'il fuit, et choisit avec un peu de hasard. |
| **S'entraîner** | Entre deux combats (écran « Le Roi Démon se relève… »), il s'entraîne en arrière-plan sur tout ce qu'il a vu du joueur, avec une **révision** d'exemples généraux pour ne pas oublier l'essentiel. |
| **Clairvoyance** | Au cycle 1, il se fie peu à ses prédictions et hésite. Il en tire pleinement parti à partir du cycle 6. C'est la courbe de progression du boss. |
| **Mémoire** | Le cerveau, les observations et la progression sont sauvegardés (`Application.persistentDataPath/MaouSama`). Il se souvient de vous d'une session à l'autre. |

Au premier lancement, il part d'un **cerveau de base** livré avec le jeu (`Assets/StreamingAssets/MaouSama`). Ce cerveau a été entraîné en laboratoire sur 253 755 actions de 6 styles de joueurs simulés.

### Résultats du laboratoire

Ces résultats viennent de 40 parties de 8 cycles par style. Le cerveau de base est entraîné **sans** le style testé, ce qui correspond à un joueur inconnu. Rapport complet : `Tools/Simulation/resultats-entrainement.txt`.

| Joueur simulé | Boss à règles | Boss qui apprend, cycle 1 | cycles 6-8 |
|---|---|---|---|
| Bourrin | 71 % | 60 % | 97 % |
| Mage | 64 % | 62 % | 88 % |
| Dasheur | 26 % | 38 % | 81 % |
| Prudent | 17 % | 35 % | 54 % |
| Équilibré | 60 % | 68 % | 92 % |
| Étrange (habitudes inédites) | 25 % | 42 % | 92 % |

*(Pourcentages : combats gagnés par le Roi Démon.)*

- Au cycle 1, le Roi Démon est à peu près au niveau d'un boss classique. Il devient ensuite bien plus redoutable.
- Juste avant une attaque du joueur, il la juge **3 à 11 fois** plus probable que d'habitude.
- Face au joueur aux habitudes inédites, l'entraînement entre les cycles **double** ce flair (×3,5 → ×6,3).

---

## Organisation du projet

```
Assets/
  NeuralNet/              ← COPIE du moteur de réseau de neurones (écrit dans DessinIA ; ne pas modifier ici)
  _Project/
    Core/                 ← LE JEU SANS UNITY (C# pur, testé en .NET) :
                            CombatSim (règles du combat), Observation, PlayerModel, PlayerTraining,
                            RuleBasedBoss / AdaptiveBoss, bots joueurs, FightRunner
    Scripts/
      Game/               ← FightDirector (boucle, cycles, entraînement en arrière-plan), BossMemory, FighterView
      Hero/               ← HeroInput (clavier / manette)
      Combat/             ← affichage : CharacterVisual, caméra, arène
      UI/                 ← FightHud (barres, recharges, prédictions, annonces)
    Editor/               ← menu Maou-Sama (construire l'arène, démos)
    Tests/EditMode/       ← 12 tests Unity (Test Runner)
  StreamingAssets/MaouSama/ ← cerveau de base + exemples de révision
Tools/
  sync-neuralnet.ps1      ← recopie le moteur depuis DessinIA
  Simulation/             ← .NET : MaouSama.Core (les MÊMES fichiers que Unity), 23 tests, et le Labo
```

**Pourquoi un cœur sans Unity ?** Le combat est une simulation déterministe à 60 pas par seconde. Unity se contente de l'afficher et de lui transmettre les commandes. Le même code tourne donc en .NET : on le teste en une seconde, on simule des milliers de combats pour entraîner le cerveau, et ce qui est entraîné en laboratoire fonctionne à l'identique dans le jeu (vérifié en phase U1).

### Le laboratoire

```powershell
cd Tools\Simulation
dotnet test                                                    # 23 tests du combat et de l'IA
dotnet run -c Release --project MaouSama.Lab -- balance        # équilibrage : bots contre le boss à règles
dotnet run -c Release --project MaouSama.Lab -- train 200      # entraîne et exporte le cerveau de base
dotnet run -c Release --project MaouSama.Lab -- adapt 40       # le boss s'adapte-t-il ? (cycles, témoin sans apprentissage)
```

Les réglages du combat (PV, dégâts, recharges, préparations) se modifient dans `Core/CoreTypes.cs` pour le labo et les valeurs par défaut, ou dans l'Inspector de l'objet **Combat** de la scène. Après un changement de règles, relancez `balance`, puis `train` pour que le cerveau de base corresponde.

---

## Feuille de route

| Phase | Contenu | État |
|---|---|---|
| U0 | Projet Unity 2D, moteur NeuralNet intégré | ✔ |
| U1 | Le moteur donne exactement les mêmes réponses dans Unity qu'en .NET | ✔ 5 tests |
| U2 | Combat jouable : héros (coup, dash, sort), Roi Démon (coup, sort, parade), cycles, interface | ✔ |
| U3 | Enregistrer les observations : la situation et l'action du joueur | ✔ |
| U4 | PlayerModel : prédire le joueur, entraîné entre les combats, mémoire sauvegardée | ✔ |
| U5 | Roi Démon adaptatif : décisions selon la prédiction, clairvoyance croissante | ✔ |
| — | Cerveau de base entraîné et évalué en laboratoire | ✔ |
| U6 | Équilibrage fin avec de vrais joueurs, graphismes, sons, menus | à faire |

Version d'Unity : **6000.3.24f1** (rendu 2D URP, Input System, Unity Test Framework).
