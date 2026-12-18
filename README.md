# Event Pipeline Inspector (XrmToolBox)

Que se passe-t-il exactement quand un enregistrement de la table X reçoit le message Y ?
Event Pipeline Inspector réunit sur une seule frise ordonnée tout ce que Dataverse déclenche :
- steps de plugins, webhooks, service endpoints et Custom API ;
- workflows classiques temps réel et en arrière-plan ;
- cloud flows, y compris ceux créés hors solution ;
- règles métier ;
- colonnes calculées et cumulatives, doublons, SLA, acheminement ;
- JavaScript de formulaire.

Il y ajoute une simulation de modification de champ, 15 règles d'alerte et un export de documentation. L'outil est en **lecture seule** : rien n'est jamais écrit dans l'environnement analysé.

Spécifications complètes : [Pipeline Inspector – Spécifications du plugin XrmToolBox.md](Pipeline%20Inspector%20–%20Spécifications%20du%20plugin%20XrmToolBox.md).

## Fonctionnalités

| Module | Contenu |
| --- | --- |
| Frise unifiée | Couloirs PreValidation, PreOperation, MainOperation, opération de la plateforme, PostOperation, Commit, Asynchrone. Zone transactionnelle, badge « ordre non déterministe », bandeau des règles métier de portée Entité. Vue Tableau triable (automatique au-delà de 30 éléments). |
| Simulation | Colonnes cochées → se déclenche / conditionnel / ne se déclenche pas, avec la raison. Effet domino vague après vague (8 au maximum) :<br>• écritures des branches If/Else (workflows, règles métier), If/Switch (flows) et conditions de déclenchement des flows, évaluées sur les valeurs d'exemple ;<br>• workflows enfants suivis récursivement ;<br>• cascades Assign/Delete des relations 1:N ;<br>• Assign/SetState implicites ;<br>• hypothèse pessimiste pour les écritures inconnues.<br>La simulation porte toujours sur le pipeline complet, quels que soient les filtres d'affichage. Elle estime aussi le temps synchrone. |
| Alertes | A01 à A15 : boucle, Update sans filtrage, rang en double, plugin lent, taux d'échec, jobs async conservés, image complète, appel externe synchrone, impersonation invalide, flow trop large, conflit d'écriture, plugin sur lecture, couche non managée, workflow classique, élément inactif. Seuils réglables, alertes ignorables par environnement. |
| Mode observé | Plugin Trace Log regroupé par corrélation, pipelines enfants imbriqués par profondeur. |
| Export | Markdown, Excel, HTML autonome, Mermaid, JSON, presse-papier. Export multi-tables ou d'une solution entière avec sommaire. Comparaison de deux environnements (DEV ↔ PROD). |
| Écritures du code | Fichier d'annotations local, déclarable depuis le panneau de détails. Il couvre les plugins, les webhooks et service endpoints (écritures du système externe) et les activités de workflow personnalisées, avec les gardes `depth` et `preimage`. La lecture de l'assembly est active par défaut ; elle repère `entity["x"] = …`, les setters early-bound et les gardes `context.Depth` / PreImage. |

Raccourcis : `Ctrl+F` recherche, `F5` rafraîchir, `Ctrl+E` export.
Le menu `⋯` > **Environnement de démonstration** permet d'essayer l'outil sans connexion.

## Prérequis

- Rôle **Administrateur système**. Il est vérifié au chargement et un avertissement s'affiche s'il manque.
- Les cloud flows hors solution sont toujours inclus. Les abonnements `callbackregistration` sans définition de flow lisible apparaissent comme « Abonnement Dataverse », car ils s'exécutent réellement.

## Structure

```text
PipelineInspector.sln
├─ src/PipelineInspector.Core/     cœur testable (aucune dépendance WinForms)
│  ├─ Model/       EventNode, EventGraph, Alert, SimulationResult, ObservedExecution
│  ├─ Readers/     plugins, workflows, cloud flows, règles métier, Custom API, doublons, SLA,
│  │               acheminement, JavaScript, statistiques, solutions, utilisateurs, couches, trace log
│  ├─ Parsing/     XAML des workflows, clientdata des flows, filtres OData, lecture d'assembly
│  ├─ Engine/      EventGraphBuilder, PipelineOrderer, SimulationEngine, DemoEnvironment
│  ├─ Rules/       RuleEngine + A01…A15
│  ├─ Export/      Markdown, Excel, HTML, Mermaid, JSON, texte, multi-tables
│  └─ Comparison/  comparaison d'environnements
├─ src/PipelineInspector.XTB/      plugin XrmToolBox (frise, détails, onglets, dialogues)
├─ tests/PipelineInspector.Tests/  xUnit
└─ build/                          nuspec et script de packaging
```

Extensibilité : une nouvelle source, une nouvelle règle ou un nouvel export est une classe qui implémente `IEventSourceReader`, `INodeEnricher`, `IAlertRule` (ou `AlertRuleBase`) ou `IExporter`. Elle est découverte par réflexion.

## Construire

```powershell
dotnet build PipelineInspector.sln -c Release
dotnet test tests/PipelineInspector.Tests/PipelineInspector.Tests.csproj -c Release
# Package NuGet XrmToolBox (télécharge nuget.exe) ; -Deploy copie dans le dossier Plugins local
./build/pack.ps1 -Deploy
```

Déploiement : `Plugins\PipelineInspector.dll` et ses dépendances dans `Plugins\PipelineInspector\`. Ce sous-dossier isole ClosedXML et OpenXml des autres outils. Le SDK Dataverse et Newtonsoft.Json sont fournis par XrmToolBox et ne sont pas embarqués.

## Fichiers de configuration

Dans `%APPDATA%\MscrmTools\XrmToolBox\Settings\PipelineInspector\` :
- `settings.json` : seuils A04/A05, préfixes ignorés, règles désactivées, alertes ignorées par organisation, options, langue ;
- `annotations.json` : colonnes écrites par plugin type, par exemple :

```json
{
  "Contoso.Plugins.Account.CalculateCreditLimit": {
    "writes": { "account": [ "creditlimit" ] },
    "creates": [ "task" ],
    "notes": "Met à jour le compte parent"
  }
}
```

## Limites connues

- Écritures du code : annotations, lecture approximative de l'assembly ou mode observé. Ce qui reste inconnu est traité par l'hypothèse pessimiste (résultat « conditionnel »).
- Conditions : seules les comparaisons entre une colonne de la ligne et une valeur fixe sont évaluées. Le reste (variables, lignes liées, attentes, boucles « Appliquer à chacun ») est classé « conditionnel ».
- Un système externe qui réécrit dans Dataverse lance une nouvelle opération, avec une autre corrélation. Ses écritures ne sont connues que si elles sont déclarées dans les annotations.
- La position exacte des règles métier de portée Entité dans le pipeline reste à confirmer. Elles sont affichées dans un bandeau séparé.
- Les configurations sécurisées des steps ne sont jamais lues.

## Licence

MIT
