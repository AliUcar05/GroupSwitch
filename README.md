# GroupSwitch

**GroupSwitch** est une application web de gestion des groupes pédagogiques et des demandes de changement de groupe. Elle permet aux étudiants de consulter leurs affectations et de soumettre des demandes, tandis que le coordinateur gère les étudiants, les activités, les groupes et les échanges.

Les changements tiennent compte de la capacité des groupes et des horaires récupérés depuis **Hyperplanning**. Une intégration avec **Groq** aide à interpréter les motifs des demandes et à rechercher des solutions, sans remplacer les contrôles du backend ni la décision du coordinateur.

Le projet est composé d'un **frontend Angular** et d'une **API REST ASP.NET Core**, exécutés séparément.

## Aperçu de l’application

Le tableau de bord du coordinateur affiche les effectifs et les demandes en attente. Les captures présentent des données fictives.

![Tableau de bord du coordinateur avec 21 étudiants, 10 groupes et 4 demandes en attente](docs/images/accueil.png)

<details>
<summary>Suivre une demande de changement du G1 vers le G2</summary>

### Demande de l’étudiant

Adam travaille le lundi matin. Il demande à rejoindre le groupe 2 du bloc IODA B2. Sa demande reste en attente pendant l’examen du dossier.

![Demande de changement de groupe en attente dans l’espace étudiant](docs/images/demande.png)

### Horaire du groupe demandé

Le cours de bases de données du G2 a lieu le mercredi 4 novembre de 14 h à 16 h. Le lundi matin est libre.

![Horaire du groupe IODA B2 G2 pour la semaine du 2 novembre 2026](docs/images/horaire.png)

### Vérification par le coordinateur

Adam suit aussi un cours de programmation en B1 le mercredi de 15 h à 17 h. GroupSwitch signale au coordinateur que les deux cours se chevauchent de **15 h à 16 h**.

![Conflit entre bases de données et programmation lors de l’examen de la demande](docs/images/conflit.png)

</details>

<details>
<summary>Voir les effectifs et les échanges entre groupes</summary>

### Répartition des étudiants

Le coordinateur peut comparer les effectifs avec les capacités et exporter les listes en CSV ou en PDF.

![Effectifs des groupes IODA B3 et options d’export](docs/images/groupes.png)

### Échange proposé en B1

Emma souhaite passer du G1 au G2, Lucas du G2 au G3 et Lea du G3 au G1. Si le coordinateur valide ces trois demandes ensemble, chaque groupe garde le même effectif.

![Proposition d’échange entre Emma, Lucas et Lea](docs/images/echange.png)

</details>

## 1. Technologies et outils

| Composant | Technologies | Utilisation |
| --- | --- | --- |
| Frontend | Angular 22, TypeScript, HTML, CSS | Interface des étudiants et du coordinateur |
| Backend | C#, ASP.NET Core Web API, .NET 8 | Endpoints HTTP, logique métier et contrôle des accès |
| Base de données | SQLite, Entity Framework Core | Persistance, relations, contraintes et migrations |
| Authentification | JWT, ASP.NET Core Authentication/Authorization | Connexion et autorisations par rôle |
| Temps réel | ASP.NET Core SignalR | Actualisation des demandes et notifications |
| Horaires | Playwright, Chromium, Hyperplanning | Récupération des séances et vérification des conflits |
| Intelligence artificielle | API Groq, `openai/gpt-oss-20b` | Analyse des motifs et extraction de critères de recherche |
| Documents | CSV, QuestPDF | Import/export et génération de listes imprimables |
| Tests et développement | xUnit, Swagger/OpenAPI, Git, Visual Studio ou CLI .NET | Vérification, exploration de l'API et développement |

## 2. Architecture

```text
GroupSwitch/
├── GroupSwitch/                      # API ASP.NET Core, contrôleurs et Hub SignalR
├── GroupSwitch.Business/             # Services, interfaces et règles métier
├── GroupSwitch.Data/                 # Entités EF Core, DbContext et migrations
├── GroupSwitch.Tests/                # Tests automatisés xUnit
├── GroupSwitch.HyperplanningCapture/ # Utilitaire de capture Hyperplanning
├── frontend/                         # Application Angular
└── GroupSwitch.sln
```

L'architecture sépare l'affichage, les règles métier et la persistance :

```text
Angular
   │  HTTP / JSON (API REST)
   ▼
ASP.NET Core (Controllers)
   │
   ▼
Business (Services et règles métier)
   │
   ▼
Data (Entity Framework Core)
   │
   ▼
SQLite

API ── SignalR ──► Angular (notifications en temps réel)
```

Les contrôleurs reçoivent les requêtes HTTP et délèguent le traitement aux services métier. Les services utilisent Entity Framework Core pour consulter ou modifier les données. Les interfaces et l'injection de dépendances, configurées dans `GroupSwitch/Program.cs`, facilitent la séparation des responsabilités et les tests.

## 3. Installation et démarrage

### Prérequis

- **SDK .NET 8** ;
- **Node.js 24** (à partir de 24.15.0) et **npm** pour Angular 22 ;
- **Git** pour récupérer le projet ;
- **Chromium via Playwright** pour la synchronisation Hyperplanning ;
- une **clé API Groq** pour utiliser l'analyse IA.

Les commandes ci-dessous sont prévues pour **PowerShell** sous Windows, depuis la racine contenant `GroupSwitch.sln`.

### 3.1. Installation du backend

Restaurer les dépendances :

```powershell
dotnet restore .\GroupSwitch.sln
```

Configurer les secrets de développement pour le projet API :

```powershell
dotnet user-secrets set "Jwt:Key" "REMPLACER_PAR_UNE_CLE_ALEATOIRE_LONGUE" --project .\GroupSwitch
dotnet user-secrets set "SeedAdmin:Password" "REMPLACER_PAR_UN_MOT_DE_PASSE" --project .\GroupSwitch
dotnet user-secrets set "UserImport:TemporaryPassword" "REMPLACER_PAR_UN_MOT_DE_PASSE_TEMPORAIRE" --project .\GroupSwitch
dotnet user-secrets set "Groq:ApiKey" "REMPLACER_PAR_LA_CLE_API_GROQ" --project .\GroupSwitch
```

La clé JWT doit être suffisamment longue et aléatoire (**au moins 32 octets**). Les clés, mots de passe et jetons ne doivent pas être placés dans les fichiers de configuration partagés.

Installer l'outil EF Core si nécessaire, puis appliquer les migrations :

```powershell
dotnet tool install --global dotnet-ef --version 8.0.0
dotnet ef database update --project .\GroupSwitch.Data --startup-project .\GroupSwitch
```

Installer Chromium pour Playwright après compilation de l'API :

```powershell
dotnet build .\GroupSwitch\GroupSwitch.Api.csproj
powershell -ExecutionPolicy Bypass -File .\GroupSwitch\bin\Debug\net8.0\playwright.ps1 install chromium
```

Démarrer ensuite le backend :

```powershell
dotnet dev-certs https --trust
dotnet run --project .\GroupSwitch --launch-profile https
```

Avec le profil de développement fourni, l'API est accessible sur **https://localhost:7048** et Swagger sur **https://localhost:7048/swagger**. Visual Studio peut également lancer l'API avec le profil `https`.

### 3.2. Installation du frontend

Dans un **deuxième terminal** :

```powershell
cd frontend
npm ci
npm start
```

Ouvrir **http://localhost:4200**. L'adresse de l'API utilisée par Angular est définie dans `frontend/src/app/config/api.ts` ; elle doit correspondre au port HTTPS du backend.

### 3.3. Première connexion

Au premier lancement de l'API en environnement `Development`, un compte coordinateur est créé s'il n'existe pas :

- **Identifiant :** `medol`
- **Mot de passe :** valeur configurée dans `SeedAdmin:Password`

Les comptes étudiants peuvent ensuite être créés par le coordinateur, notamment par import CSV. Leur mot de passe temporaire est défini dans `UserImport:TemporaryPassword`. Chaque utilisateur peut modifier son mot de passe depuis l'application.

## 4. Fonctionnement de l'application

### Rôles et permissions

| Fonctionnalité | Student | Coordinator |
| --- | :---: | :---: |
| Consulter ses groupes et ses cours | Oui | Gestion des affectations |
| Consulter les effectifs des groupes | Oui | Oui |
| Consulter les listes nominatives des groupes | Non | Oui |
| Soumettre et suivre ses demandes | Oui | Consultation et traitement |
| Gérer ses inscriptions aux activités | Oui | Oui |
| Créer et modifier les étudiants, blocs et groupes | Non | Oui |
| Gérer les affectations et catégories virtuelles | Non | Oui |
| Importer les données et lancer la répartition initiale | Non | Oui |
| Accepter, refuser et appliquer des échanges | Non | Oui |
| Synchroniser Hyperplanning et consulter les analyses IA | Non | Oui |
| Exporter les groupes en CSV et PDF | Non | Oui |
| Modifier son mot de passe | Oui | Oui |

Les opérations sensibles sont contrôlées **côté API**, et pas seulement en masquant les boutons du frontend.

### Demandes de changement

Une demande porte sur **une affectation dans un bloc précis**. L'étudiant sélectionne son groupe souhaité et fournit un motif. La demande passe par les états `Pending`, `Accepted` ou `Rejected`.

Le coordinateur examine les demandes. Lors d'une acceptation ou d'un déplacement direct (`Move`), le backend vérifie notamment que le groupe cible appartient au bon bloc, que sa capacité est respectée et que les horaires permettent le changement. Les affectations de l'étudiant dans les autres blocs ne sont pas modifiées.

### Échanges entre étudiants

Lorsqu'un changement direct n'est pas possible, le système peut rechercher un cycle de demandes, par exemple :

```text
Étudiant 1 : G1 → G2
Étudiant 2 : G2 → G3
Étudiant 3 : G3 → G1
```

Le coordinateur peut valider l'échange proposé. Les affectations sont modifiées dans une **transaction EF Core** : si une opération échoue, l'ensemble est annulé afin d'éviter une situation partiellement modifiée.

## 5. Modèle de données

| Entité | Rôle |
| --- | --- |
| `Student` | Identité et matricule de l'étudiant |
| `StudyBlock` | Bloc d'études (`IODA B1`, `IODA B2`, etc.) |
| `PedagogicalGroup` | Groupe d'un bloc et capacité maximale |
| `Assignment` | Affectation d'un étudiant dans un groupe pour un bloc |
| `Activity`, `StudentActivity` | Activités proposées et inscriptions de l'étudiant |
| `VirtualCategory`, `StudentVirtualCategory` | Catégories utilisées pour organiser la répartition |
| `ChangeRequest` | Groupe actuel, groupe souhaité, motif et statut |
| `ScheduledSession`, `HyperplanningSync` | Séances récupérées et historique des semaines synchronisées |
| `AppUser` | Compte, rôle et mot de passe haché |
| `Notification`, `NotificationRead` | Notifications et état de lecture |

Une contrainte d'unicité sur **`(StudentId, StudyBlockId)`** dans `Assignment` empêche d'attribuer deux groupes simultanés à un étudiant pour le même bloc. Il peut néanmoins avoir des affectations dans plusieurs blocs, ainsi que des inscriptions aux activités correspondantes.

Les **groupes pédagogiques** `G1`, `G2`, `G3`, `G4` sont distincts des **sous-groupes Hyperplanning** `A` et `B` : ces derniers servent à identifier certaines séances et ne remplacent pas les affectations pédagogiques.

## 6. Importation CSV et répartition initiale

### Fichiers CSV

Les imports sont réservés au coordinateur. Le format est **UTF-8**, avec `;` comme séparateur, une ligne d'en-tête et une taille maximale de **2 Mo** par fichier. Les fichiers sont envoyés en `multipart/form-data` avec le champ `file`.

| Données | Endpoint | En-tête CSV |
| --- | --- | --- |
| Étudiants | `POST /api/Csv/import/students` | `StudentNumber;FirstName;LastName;Email` |
| Groupes | `POST /api/Csv/import/groups` | `StudyBlock;Group;Capacity` |
| Activités | `POST /api/Csv/import/activities` | `StudyBlock;Activity` |
| Affectations | `POST /api/Csv/import/assignments` | `StudentNumber;StudyBlock;Group` |
| Cours des étudiants | `POST /api/Csv/import/student-activities` | `StudentNumber;StudyBlock;Activity` |
| Comptes étudiants | `POST /api/Csv/import/users` | `StudentNumber;Username` |

Des fichiers d’exemple utilisant ces en-têtes sont disponibles dans le dossier `CSV_Examples/`.

Exemple d'import d'étudiants :

```csv
StudentNumber;FirstName;LastName;Email
DEMO1001;Emma;Martin;emma.martin@example.com
DEMO1002;Lucas;Bernard;lucas.bernard@example.com
```

Créer d'abord les blocs (`IODA B1`, `IODA B2`, etc.) dans l'interface, puis importer les groupes, activités et étudiants, suivis des affectations, inscriptions et comptes. Les références aux groupes et activités doivent correspondre aux noms existants. Chaque import produit un bilan indiquant les lignes enregistrées et les erreurs, sans arrêter tout le traitement à la première ligne invalide.

Les comptes créés par import sont des comptes `Student` et reçoivent le mot de passe temporaire configuré côté serveur ; aucun mot de passe ne figure dans le CSV.

### Répartition initiale

La répartition initiale affecte les étudiants éligibles aux groupes d'un bloc en respectant les **capacités** et en recherchant un **équilibre entre les catégories virtuelles**. Le coordinateur prévisualise le résultat avant son application.

```http
POST /api/distribution/preview
Content-Type: application/json

{"studyBlockId":1,"seed":2027}
```

Le backend retourne un plan de répartition accompagné d'un `planHash`. La validation utilise les mêmes paramètres et l'empreinte du plan :

```http
POST /api/distribution/apply
Content-Type: application/json

{"studyBlockId":1,"seed":2027,"expectedPlanHash":"PLAN_HASH_RETOURNE"}
```

La **seed** rend la partie aléatoire reproductible. Le `planHash` évite d'appliquer un plan différent de celui prévisualisé. La validation finale est effectuée par le backend.

## 7. Hyperplanning et conflits horaires

La synchronisation Hyperplanning est réalisée avec **Playwright et Chromium**. Le navigateur ouvre l'instance Hyperplanning configurée, puis le service exploite les réponses du site pour récupérer les séances associées aux promotions et semaines sélectionnées.

```text
Hyperplanning → Playwright → Extraction/normalisation → ScheduledSession (SQLite)
```

Le service enregistre les cours, leurs dates, heures, promotions et groupes, ainsi que l'état des semaines synchronisées dans `HyperplanningSync`. La synchronisation peut être lancée dans l'interface du coordinateur, via l'API `POST /api/Hyperplanning/synchronize` ; son avancement est accessible sur `GET /api/Hyperplanning/synchronize/status`.

Le service `TimetableService` calcule ensuite les chevauchements **en C#**, sur les activités réellement suivies par l'étudiant, y compris celles d'autres blocs et les sous-groupes `A/B`. Trois résultats sont possibles :

| État | Signification |
| --- | --- |
| `Compatible` | Aucun chevauchement détecté avec les données disponibles et attendues |
| `Conflict` | Au moins deux séances se chevauchent |
| `Unknown` | Les informations sont insuffisantes pour conclure (semaine, cours ou groupe manquant) |

Une compatibilité inconnue n'est pas considérée comme un horaire libre : le déplacement peut être bloqué afin d'éviter de valider un changement sans données suffisantes. Les paramètres de connexion, l'année académique et la période de vérification figurent dans les sections `Hyperplanning` et `HyperplanningBrowser` de `GroupSwitch/appsettings.json`.

### Vérifier une semaine passée en développement

La configuration par défaut couvre la période du 2 novembre au 20 décembre 2026 inclus. La vérification commence au plus tôt à la date du jour à Bruxelles. Après le 20 décembre, le résultat est donc `Unknown`. L’API et l’interface acceptent les semaines 1 à 14 de cette année académique.

Pour rejouer la semaine 8 du 2 au 8 novembre sur une base de démonstration, arrêter l’API puis exécuter cette commande à la racine de la solution dans une nouvelle fenêtre PowerShell.

```powershell
$env:Hyperplanning__IncludePastSessions = "true"
$env:Hyperplanning__FromDate = "2026-11-02"
$env:Hyperplanning__UntilExclusive = "2026-11-09"
dotnet run --project .\GroupSwitch --launch-profile https
```

Cette option est réservée à l’environnement `Development`. Elle utilise l’ensemble de la période sélectionnée pour les conflits et les préférences horaires. Fermer ce terminal après la démonstration pour retrouver les paramètres habituels. Les opérations de validation enregistrent réellement les changements dans la base.

### Reproduire un conflit entre les blocs B1 et B2

Dans **Groups → Manage Blocks**, créer les blocs `IODA B1` et `IODA B2` s’ils sont absents. Après l’import des six CSV de la section 6, compléter les groupes dans **Groups**. Le bloc B1 doit contenir `IODA B1 - G1` à `IODA B1 - G4` et le bloc B2 doit contenir `IODA B2 - G1` et `IODA B2 - G2`. Dans **Hyperplanning**, saisir 8 dans les deux champs de semaine et synchroniser chaque bloc à tour de rôle. Vérifier les deux lignes dans **Imported Weeks**.

Les CSV utilisent des intitulés fictifs pour illustrer l’import. Ils n’ont aucune séance dans l’horaire de la HELB. Pour cet essai, utiliser la semaine passée configurée ci-dessus et les cours issus de la synchronisation.

1. Se connecter avec le compte étudiant `demo.lea`. Dans **My Courses**, retirer les deux inscriptions fictives avec **Remove**, puis ajouter **Mathématiques générales** en B1 et **Algorithmique III** en B2 avec **Add Course**.
2. Dans **Change Requests**, demander le passage du G1 au G2 en **B2** et saisir un motif. L’affectation en B1 reste le G1.
3. Avec le compte coordinateur, ouvrir la demande avec **Review**. Dans l’horaire récupéré pour le mercredi 4 novembre 2026, les deux cours se chevauchent de 13 h 15 à 15 h 15. Le résultat attendu est `Conflict` si les séances publiées sont inchangées.

### Tester un échange à trois en B1

Après avoir refusé la demande B2 de cet exemple, déplacer Léa du G1 au G3 en B1 avec **Move**. Pour `demo.emma` et `demo.lucas`, remplacer le cours fictif par **Mathématiques générales** en B1. Avec les trois comptes étudiants, demander respectivement le passage d’Emma du G1 au G2, de Lucas du G2 au G3 et de Léa du G3 au G1. Laisser les trois demandes en attente.

Dans **Change Requests → 3+ Student Exchanges**, sélectionner **IODA B1**, examiner la proposition et la valider. Vérifier les trois nouvelles affectations et le maintien de Léa dans le G1 de B2.

### Exemple hors ligne

Le fichier `samples/Hyperplanning/IODA_B2_S08.json` est une capture pour tester la lecture des données hors ligne. La synchronisation de l’interface interroge le site de la HELB. Une semaine absente ou un cours sans séance reste signalé par `Unknown`.

## 8. Intelligence artificielle : Groq

L'IA intervient dans l'**analyse des motifs** des demandes et l'**aide à la recherche de solutions**. L'appel au modèle est effectué par le backend dans `GroqAiAnalysisService`, avec le modèle configuré dans `Groq:Model` (`openai/gpt-oss-20b` par défaut).

Le processus est le suivant :

1. L'étudiant rédige un motif libre dans sa demande de changement.
2. Le service Groq extrait un **résumé**, des **préférences**, des **contraintes déclarées**, des **activités mentionnées ou nécessaires** et les éventuelles **incertitudes**.
3. Le backend valide et normalise la réponse JSON et confronte les noms de cours au catalogue d'activités existant.
4. `SolutionSearchService` utilise les critères structurés pour rechercher des possibilités de changement pertinentes.
5. Les capacités, les affectations et les conflits d'horaires sont **vérifiés par les services C#** ; le coordinateur conserve la décision finale.

Structure simplifiée d'une réponse :

```json
{
  "summary": "The student would prefer to avoid Wednesday afternoons.",
  "preferences": ["Avoid Wednesday afternoon"],
  "hardConstraints": [],
  "mentionedActivities": [],
  "requiredActivities": [],
  "uncertainties": [],
  "timePreferences": [
    {
      "kind": "avoid",
      "day": "Wednesday",
      "startTime": "12:00",
      "endTime": "18:00",
      "mandatory": false
    }
  ]
}
```

**Configuration :** `Groq:BaseUrl` et `Groq:Model` sont définis dans `appsettings.json` ; `Groq:ApiKey` est fourni via les User Secrets. La requête d'analyse est exposée par `POST /api/Ai/analyze` et la recherche de solutions par `POST /api/solutions/change-request/{id}`.

**Limites et choix de fiabilité :** la sortie d'un modèle peut être incorrecte, ambiguë ou indisponible. Elle est donc traitée comme une donnée non fiable et ne peut pas modifier directement les groupes ni décider de la compatibilité des horaires. Si Groq ne répond pas, le coordinateur peut toujours traiter les demandes par le fonctionnement classique de l'application.

## 9. SignalR et notifications

L'API expose un Hub SignalR sur **`/hubs/notifications`**. Lorsqu'une demande est créée, acceptée ou refusée, `NotificationService` enregistre une notification puis publie l'événement **`NotificationReceived`**. Le frontend réactualise les informations concernées sans recharger manuellement la page.

Les notifications sont adressées aux destinataires autorisés : groupe `coordinators` pour les coordinateurs, groupe `student-{id}` pour chaque étudiant. L'appartenance à ces groupes est déterminée par les claims du JWT validé, et non par un groupe choisi librement par le navigateur.

L'API REST reste utilisée pour lire et modifier les données ; SignalR sert à signaler les événements aux clients connectés.

## 10. Authentification et sécurité

La connexion passe par **`POST /api/Auth/login`**. Après validation des identifiants, l'API délivre un JWT signé, valable **30 minutes**, contenant l'identité de l'utilisateur, son rôle (`Student` ou `Coordinator`) et, pour les étudiants, leur identifiant étudiant.

Angular conserve le jeton dans `sessionStorage` durant la session et le transmet avec les appels authentifiés :

```http
Authorization: Bearer <JWT>
```

Le backend vérifie **la signature, l'émetteur, l'audience et l'expiration** du jeton et contrôle les rôles et les droits sur les ressources. Les mots de passe sont stockés sous forme de hachages via `PasswordHasher<AppUser>` ; ils ne sont pas enregistrés en clair.

Les restrictions concernent notamment la gestion des comptes, les imports, les affectations, les échanges, les exports et l'accès aux demandes personnelles. Les notifications SignalR privées sont également protégées.

Le stockage du JWT dans `sessionStorage` simplifie la session côté frontend, mais exige une vigilance contre les attaques **XSS** : un script malveillant exécuté dans la page pourrait accéder au jeton. L'application utilise HTTPS pour les communications locales avec l'API.

## 11. Exports CSV et PDF

Le coordinateur peut exporter **un groupe** ou **l'ensemble des groupes d'un bloc**, depuis l'interface ou les endpoints :

- `GET /api/Csv/export/groups?studyBlockId=1`
- `GET /api/Csv/export/groups/pdf?studyBlockId=1`

Le paramètre facultatif `groupId` permet de limiter l'export à un groupe précis. Les exports comprennent les informations du bloc et des groupes, leurs capacités, leurs effectifs et les étudiants affectés.

Le **CSV** utilise le séparateur `;` et l'encodage **UTF-8 avec BOM** pour faciliter l'ouverture dans un tableur. Le **PDF**, généré avec **QuestPDF**, présente des listes lisibles et paginées. Les exportations sont réservées au coordinateur et ne mélangent pas les affectations de blocs différents.

## 12. Tests automatisés

Les tests xUnit se lancent depuis la racine :

```powershell
dotnet test .\GroupSwitch.Tests\GroupSwitch.Tests.csproj
```

Ils couvrent les principales règles métier : unicité et capacité des affectations, changements entre plusieurs blocs, échanges à deux ou trois étudiants, **atomicité des transactions**, détection des conflits horaires, gestion des sous-groupes Hyperplanning, imports et exports, validation des réponses IA et recherche de solutions.

Des tests de sécurité vérifient également les accès sans authentification, les restrictions de rôle, les JWT invalides ou expirés et les notifications SignalR destinées aux utilisateurs autorisés.

Les **100 tests xUnit** ont réussi, dont 18 tests d’autorisation JWT, 8 tests de sécurité SignalR et 3 tests de routage des notifications. Les tests de Groq utilisent des réponses simulées.

Une fois les dépendances installées, exécuter les vérifications Angular depuis la racine du dépôt.

```powershell
Set-Location .\frontend
npm test -- --watch=false
npm run build
Set-Location ..
```

Les **12 tests Angular** ont réussi. La compilation de production aboutit avec des avertissements de taille sur le chargement initial et certaines feuilles de style.

## 13. Choix d'implémentation

Quelques décisions structurent le projet :

| Choix | Justification |
| --- | --- |
| API REST séparée d'Angular | Sépare la présentation du traitement métier ; le frontend ne communique jamais directement avec SQLite. |
| Services métier et injection de dépendances | Centralise les règles (capacités, horaires, autorisations) et facilite les tests unitaires. |
| EF Core avec contraintes en base | Complète les validations C# et protège la cohérence des affectations. |
| Transactions lors des échanges | Garantit qu'un cycle est appliqué entièrement ou pas du tout. |
| Hyperplanning normalisé en séances | Permet de calculer les conflits en C#, sans dépendre de l'IA pour les horaires. |
| IA limitée à l'interprétation | Exploite le langage naturel tout en conservant des décisions déterministes dans le backend. |
| REST pour les opérations, SignalR pour les événements | Évite de dupliquer la logique des modifications dans le canal temps réel. |
| Prévisualisation et `planHash` de répartition | Permet de contrôler le résultat avant d'enregistrer les affectations. |

## 14. Utilisation de l'IA pendant le développement

**ChatGPT (OpenAI)** a été utilisé comme outil d'accompagnement au cours du développement, distinct du service **Groq** intégré à l'application.

Il a principalement servi de **source d'inspiration et de comparaison d'approches techniques**, d'aide à la compréhension de certaines API .NET, d'assistance au débogage et à la correction d'erreurs, ainsi qu'à la relecture du code et à la préparation des tests et de la documentation.

Par exemple, l'outil a contribué à examiner la gestion des échanges entre plusieurs étudiants et à définir un scénario de test vérifiant qu'une erreur en cours de transaction ne laisse aucune affectation partiellement modifiée. Il a également été utilisé pour repérer des répétitions dans le code, proposer des optimisations de l'import CSV et clarifier les messages de validation.

Les suggestions ont été **adaptées à l'architecture existante**, puis contrôlées par compilation, tests automatisés et essais fonctionnels. Les règles essentielles restent appliquées par le code C# et la décision finale de traitement des demandes appartient au coordinateur.
