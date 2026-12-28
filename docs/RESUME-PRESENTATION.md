# Maou-Sama : un boss qui apprend du joueur
### Résumé du projet, pour une présentation

---

## 1. L'idée

- Un jeu de combat de boss en 2D (Unity 6). Le joueur incarne un héros, face au **Roi Démon**.
- Chaque fois que le héros le terrasse, le combat recommence : le Roi Démon **se relève**, et il a **étudié la façon de jouer** du joueur.
- L'objectif est de faire un boss qui s'adapte, cycle après cycle, avec un **réseau de neurones écrit à la main**, de zéro, en C#, sans bibliothèque d'IA.

---

## 2. Le parcours, en 4 étapes

**Étape 1 : écrire le moteur de réseau de neurones (projet DessinIA)**
- Neurones, couches, fonctions d'activation (ReLU, Tanh, Sigmoid, Softmax), fonction de perte (entropie croisée), rétropropagation, descente de gradient par mini-lots, sauvegarde du « cerveau » dans un fichier.
- 13 tests automatiques. Un « test du gradient » vérifie la rétropropagation à 0,000001 près, et XOR est appris (impossible sans couche cachée).

**Étape 2 : le valider sur un vrai problème (reconnaissance de dessins)**
- Le réseau 784 → 64 → 4 reconnaît carré, cercle, triangle et croix dessinés à la souris (image de 28×28 pixels), à **99,9 %** sur des images jamais vues.
- On peut le corriger en direct (« Non, c'était un… ») sans qu'il oublie le reste, grâce à la « révision ».

**Étape 3 : porter le moteur dans Unity**
- Le même code tourne dans Unity, et la conformité est vérifiée par un test : **100 réponses sur 100 identiques au bit près** à la version .NET.
- Une prédiction prend **0,13 ms**. Le boss peut « réfléchir » des milliers de fois par seconde.

**Étape 4 : le jeu et le boss qui apprend (Maou-Sama)**
- Le combat devient une simulation en C# pur (60 pas par seconde), affichée par Unity. On peut donc tester et **simuler des milliers de combats** hors de Unity pour entraîner le boss.

---

## 3. Le combat

| Le héros | Le Roi Démon |
|---|---|
| Coup (rapide, courte portée) | Coup (préparation visible, puissant) |
| Dash (invincible, traverse le boss) | Sort (projectile) |
| Sort (projectile **imparable**) | **Parade** : bloque coup et dash, pas le sort, et étourdit le héros |
| Se déplacer à gauche ou à droite | S'approcher, reculer |

Toutes les actions ont un temps de recharge. C'est un « pierre-feuille-ciseaux » : **deviner l'action du joueur permet de choisir la bonne réponse**. On pare un coup, on frappe un joueur qui incante.

---

## 4. Le cerveau du Roi Démon : 27 → 32 → 6

**Son rôle : prédire la prochaine action du joueur.** C'est de l'**apprentissage supervisé**. Le réseau ne choisit pas lui-même les actions du boss : il **prévoit** ce que le joueur va faire.

### 27 entrées : la situation du combat, en nombres entre -1 et 1

| Groupe | Entrées | Pourquoi |
|---|---|---|
| Positions | 5 : écart entre les corps, côté du héros, position du héros, position du boss, place pour reculer avant le mur | Un joueur ne fait pas la même chose au contact et à distance, ou dos au mur |
| Points de vie | 2 : héros, boss | Un joueur blessé devient prudent |
| Recharges du héros | 3 : coup, dash, sort | Une attaque qui recharge ne peut pas être lancée : inutile de la prévoir |
| Ce que fait le boss | 6 : libre, coup en préparation, sort en préparation, parade levée, vulnérable, temps écoulé | Le joueur **réagit** au boss : il esquive un coup qui arrive, il punit un boss vulnérable |
| Recharges du boss | 3 : coup, sort, parade prêts ? | Le joueur ose plus quand la parade du boss recharge |
| Danger | 2 : un sort arrive vers le héros, héros à portée du coup du boss | Situations d'esquive |
| Dernière action du héros | 6 (une seule à 1) | Les habitudes : « après un dash, il frappe souvent » |

### 32 neurones cachés (activation ReLU)
- Le problème est **petit** : 27 entrées, 6 classes. Une seule couche de 32 neurones suffit à combiner les indices (« au contact + parade en recharge → il va frapper »).
- C'est **rapide** : environ 1 100 poids en tout. Une prédiction prend **2 microsecondes**, et un entraînement entre deux combats ne dure que quelques secondes, sans figer le jeu.
- **Peu de risque d'apprendre par cœur** : on dispose de peu d'exemples d'un même joueur (quelques centaines par combat). Un réseau plus gros les mémoriserait au lieu de généraliser.
- Pour la reconnaissance de dessins, on avait mesuré qu'ajouter des couches ne servait à rien sur un problème simple : on a gardé le plus simple qui marche.

### 6 sorties (Softmax) : une probabilité par action du joueur
- **attendre, aller à gauche, aller à droite, coup, dash, sort**
- Softmax donne des probabilités dont la somme fait 100 %. Le boss utilise **toutes les probabilités**, pas seulement la plus forte. Exemple : « 60 % coup, 30 % dash » → la parade est excellente, car elle bloque les deux.

**Taille totale : 27×32 + 32 + 32×6 + 6 = 1 094 poids et biais.**

---

## 5. Comment le boss décide (BossBrain)

1. Le cerveau prédit l'action du joueur (6 probabilités).
2. Pour chacune de ses actions, le boss calcule un **intérêt** à partir d'un tableau de gains. Parer vaut beaucoup si le joueur va frapper ou foncer, et rien contre un sort. Frapper punit un joueur qui incante ou qui attend.
3. Il choisit avec un peu de hasard, pour rester humain et ne pas être prévisible.
4. **Clairvoyance** : au cycle 1, il se fie peu à ses prédictions (20 %), puis de plus en plus jusqu'à 100 % au cycle 6. C'est la courbe de progression du boss.

---

## 6. Comment on l'a entraîné

### a) Le cerveau de base, entraîné en laboratoire avant le jeu
- Il n'y avait pas encore de vrais joueurs, donc **6 joueurs simulés** (des bots) avec des styles différents : Bourrin, Mage, Dasheur, Prudent, Équilibré, et un **joueur « Étrange »** aux habitudes inhabituelles.
- **1 200 combats simulés** (200 par style) ont donné **253 755 exemples** du type « situation → action du joueur ».
- Entraînement : 30 époques, taux d'apprentissage 0,05, mini-lots de 32.
- Résultat sur des combats jamais vus : il prédit la prochaine action du joueur **78 à 89 % du temps**, contre 35 à 49 % pour une réponse naïve (toujours l'action la plus fréquente).
- Ce cerveau est livré avec le jeu, c'est le point de départ.

### b) L'apprentissage pendant le jeu, entre deux cycles
- Pendant le combat, le jeu **enregistre** la situation et l'action du joueur : à chaque attaque, et 10 fois par seconde sinon.
- Quand le Roi Démon tombe (« Le Roi Démon se relève… »), il **s'entraîne en arrière-plan** sur tout ce qu'il a vu de ce joueur : 6 époques, taux 0,04.
- **Révision** : on mélange aux exemples du joueur des exemples « de base », pour qu'il n'oublie pas ce qu'il sait du combat en général. Sans révision, quelques combats suffiraient à fausser ses prédictions : c'est l'« oubli catastrophique ».
- Sa mémoire (cerveau, observations, cycle) est **sauvegardée** : il se souvient du joueur d'une session à l'autre.

### c) Un test honnête
- Pour mesurer ce qu'il fait face à un **joueur inconnu**, le cerveau de base est entraîné **sans** le style testé.
- Chaque chiffre est une moyenne sur 40 parties de 8 cycles.

---

## 7. Résultats

**Combats gagnés par le Roi Démon**

| Joueur simulé | Boss classique (règles fixes) | Boss qui apprend, cycle 1 | Cycles 6 à 8 |
|---|---|---|---|
| Bourrin | 71 % | 60 % | 97 % |
| Mage | 64 % | 62 % | 88 % |
| Dasheur | 26 % | 38 % | 81 % |
| Prudent | 17 % | 35 % | 54 % |
| Équilibré | 60 % | 68 % | 92 % |
| Étrange (habitudes inédites) | 25 % | 42 % | 92 % |

- **Au cycle 1**, il est au niveau d'un boss classique, donc battable. Il devient ensuite **bien plus redoutable**.
- Juste avant une attaque du joueur, il la juge **3 à 11 fois plus probable** que d'habitude.
- Face au joueur aux habitudes inédites, l'entraînement entre les cycles **double** son « flair » pour ses attaques (×3,5 → ×6,3).
- Équilibrage : le boss classique gagne 43 % des combats, et les combats sont serrés.

---

## 8. Leçons apprises

- **Le réseau ne réussit que ce qui ressemble à ce qu'il a vu.** La qualité et la variété des données comptent plus que la taille du réseau.
- **Plus de couches ≠ mieux** : sur un problème simple, la plus petite architecture qui marche est la meilleure, car elle est plus rapide et généralise mieux.
- **Un pourcentage de certitude ne dit pas si l'IA a raison** : face à l'inconnu, un réseau peut se tromper avec 98 % de certitude.
- **Mesurer honnêtement** : tester sur des joueurs jamais vus, et comparer à un « témoin » qui n'apprend pas, sinon on se trompe sur ce qui fonctionne vraiment.
- **Simuler avant de jouer** : séparer la logique du jeu de Unity a permis d'entraîner et de tester l'IA sur des milliers de combats en quelques secondes.

---

## 9. En chiffres

- Moteur de réseau de neurones écrit à la main : environ 500 lignes de C#
- Cerveau du boss : **27 → 32 → 6**, soit 1 094 paramètres
- 253 755 exemples d'entraînement, 1 200 combats simulés
- Prédiction : 2 µs ; entraînement entre deux cycles : quelques secondes
- Tests automatiques : 13 (moteur) + 23 (combat et IA) + 12 (Unity)

---

## 10. Suite possible

- Faire jouer de **vrais joueurs** pour affiner l'équilibrage et mesurer l'adaptation sur des humains.
- Graphismes, sons et animations pour remplacer les formes simples.
- Ajouter des attaques au boss, ou faire **apprendre aussi ses choix** (et non plus seulement ses prédictions), par apprentissage par renforcement.

---

### Découpage proposé pour les diapositives
1. Titre : « Maou-Sama : un boss qui apprend du joueur »
2. L'idée du jeu
3. Le parcours en 4 étapes
4. Le combat (pierre-feuille-ciseaux)
5. Le cerveau du boss : schéma 27 → 32 → 6
6. Les 27 entrées : ce que voit le boss
7. Pourquoi 32 neurones cachés et 6 sorties
8. Comment le boss décide
9. L'entraînement : en laboratoire, puis pendant le jeu
10. Résultats (tableau)
11. Leçons apprises
12. En chiffres et suite du projet
