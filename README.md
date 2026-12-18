# Pipeline Inspector (XrmToolBox)

Que se passe-t-il exactement quand un enregistrement de la table X reçoit le message Y ?
Pipeline Inspector réunit sur une seule frise ordonnée tout ce que Dataverse déclenche :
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
| Simulation | Colonnes cochées → se déclenche / conditionnel / ne se déclenche pas, avec la raison. Effet domino vague après vague (8 au maximum), cascade sur les autres tables, Assign/SetState implicites, valeurs d'exemple pour les filtres OData des flows, temps synchrone estimé. |
| Alertes | A01 à A15 : boucle, Update sans filtrage, rang en double, plugin lent, taux d'échec, jobs async conservés, image complète, appel externe synchrone, impersonation invalide, flow trop large, conflit d'écriture, plugin sur lecture, couche non managée, workflow classique, élément inactif. Seuils réglables, alertes ignorables par environnement. |
| Mode observé | Plugin Trace Log regroupé par corrélation, pipelines enfants imbriqués par profondeur. |
| Export | Markdown, Excel, HTML autonome, Mermaid, JSON, presse-papier. Export multi-tables ou d'une solution entière avec sommaire. Comparaison de deux environnements (DEV ↔ PROD). |
| Colonnes écrites par les plugins | Fichier d'annotations local, déclarable depuis le panneau de détails, ou lecture heuristique de l'assembly (IL : `entity["x"] = …`, setters early-bound). |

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

- Analyse statique : les écritures faites par le code des plugins ne sont connues que par les annotations, la lecture heuristique de l'assembly ou le mode observé.
- Les branches internes des flows et des workflows ne sont pas évaluées. Seuls les filtres OData des déclencheurs sont évalués, sur des valeurs d'exemple.
- La position exacte des règles métier de portée Entité dans le pipeline reste à confirmer. Elles sont affichées dans un bandeau séparé.
- Les configurations sécurisées des steps ne sont jamais lues.

## Licence

MIT
