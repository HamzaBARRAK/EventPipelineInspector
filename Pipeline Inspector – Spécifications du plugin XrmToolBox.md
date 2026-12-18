# Pipeline Inspector – Spécifications du plugin XrmToolBox

Dec 16, 2026 · @Hamza BARRAK

## Vision et positionnement

Pipeline Inspector répond à une question unique : « que se passe-t-il exactement quand un enregistrement de la table X reçoit le message Y ? ». L'outil réunit sur une seule frise tout ce que Dataverse déclenche, dans l'ordre réel, avec des alertes et un export de documentation.

**Problème.** Sur un projet D365 CE mature, la logique d'une table est éclatée entre plugins, workflows classiques temps réel et asynchrones, flows Power Automate déclenchés par Dataverse, règles métier et colonnes calculées. Comprendre un comportement inattendu oblige à ouvrir trois ou quatre outils et à reconstruire l'ordre de tête.

**Utilisateurs cibles.**

- Développeurs : debug, ajout d'un step sans casser l'existant, choix du rang.
- Architectes techniques : audit de performance, revue de conception, reprise d'un projet hérité.
- Consultants fonctionnels : comprendre pourquoi un champ change de valeur.
- Équipes support / TMA : diagnostic rapide en production.

**Outils existants et ce qui les différencie.**

| Outil | Ce qu'il couvre | Ce qui manque |
| --- | --- | --- |
| [Synchronous Event Order Editor](https://www.nuget.org/packages/MsCrmTools.SynchronousEventOrderEditor) | Ordre des plugins et workflows synchrones, modification du rang | Ni asynchrone, ni flows, ni alertes |
| [Plugin Steps Viewer](https://www.nuget.org/packages/mho.PluginStepsViewer) | Liste plate filtrable des steps | Plugins uniquement, pas d'ordre d'exécution |
| [FlowEventExplorer](https://www.nuget.org/packages/FlowEventExplorer) | Flows automatisés par table et événement | Flows uniquement |
| [Plugin Dependency Graph](https://packages.nuget.org/packages/XrmToolSuite.PluginDependencyGraph) | Graphe assembly → step → image, steps en double | Plugins uniquement, pas de frise ni de simulation |

**Proposition de valeur.** Pipeline Inspector est le seul outil qui combine les quatre sources sur une frise ordonnée, simule l'effet d'une modification de champ, détecte les risques et produit une documentation exportable. Il reste en lecture seule en V1 : aucun risque pour l'environnement analysé.

## Périmètre fonctionnel

Quatre modules, tous en lecture seule, construits sur un même modèle de données interne (le « graphe d'événements »).

| Module | Question à laquelle il répond | Version |
| --- | --- | --- |
| F1 – Frise unifiée | Qu'est-ce qui s'exécute, dans quel ordre, pour la table X et le message Y ? | MVP |
| F2 – Simulation de champ | Si je modifie les champs A et B, quels éléments se déclenchent vraiment ? | MVP (plugins, workflows) puis V2 (flows) |
| F3 – Alertes | Où sont les risques de boucle, de lenteur ou de mauvaise configuration ? | MVP (10 règles) puis V2 |
| F4 – Export | Comment documenter et partager l'analyse ? | MVP (Markdown, Excel) puis V2 (HTML, Mermaid) |

**Sources d'automatisation couvertes.**

| Source | Mode | Couverte en |
| --- | --- | --- |
| Steps de plugins (dont Custom API, webhooks, service endpoints) | Sync et async | MVP |
| Workflows classiques temps réel | Sync | MVP |
| Workflows classiques en arrière-plan | Async | MVP |
| Cloud flows déclenchés par Dataverse | Async (via callbackregistration) | MVP |
| Règles métier (scope Entité) | Sync côté serveur | MVP |
| Colonnes calculées et cumulatives (rollup) | Calcul à la lecture / job planifié | V2 (informatif) |
| Règles de détection de doublons, SLA, règles d'acheminement | Selon le cas | V2 (informatif) |
| JavaScript de formulaire (OnSave, OnChange) | Client | V2 (onglet séparé, hors pipeline serveur) |

**Filtres de l'écran principal.** Environnement (connexion XrmToolBox), solution (optionnelle), table, message (Create, Update, Delete, Assign, SetState, Associate, Custom API…), inclusion des éléments désactivés, inclusion des éléments managés Microsoft (msdyn\_, adx\_, etc.).

**Hors périmètre V1.** Aucune écriture (pas de changement de rang, d'activation ou de suppression). Pas d'exécution réelle de transactions. Pas d'analyse du code source des plugins au-delà de la recherche de texte dans l'assembly (V2).

## Sources de données Dataverse

Toutes les données viennent de tables système lisibles par un utilisateur ayant le rôle System Customizer ou System Administrator. Aucune API privée n'est utilisée.

| Table | Colonnes utiles | Usage |
| --- | --- | --- |
| sdkmessage | name, isprivate, customizationlevel | Liste des messages (Create, Update, Custom API…) |
| sdkmessagefilter | sdkmessageid, primaryobjecttypecode, iscustomprocessingstepallowed | Lien message ↔ table |
| sdkmessageprocessingstep | name, stage, mode, rank, filteringattributes, statecode, supporteddeployment, asyncautodelete, impersonatinguserid, eventhandler, configuration, sdkmessageid, sdkmessagefilterid, ishidden, ismanaged | Cœur de la frise : un step = une ligne |
| sdkmessageprocessingstepimage | imagetype, entityalias, attributes, messagepropertyname | Pre/Post images et leurs colonnes |
| plugintype | typename, friendlyname, pluginassemblyid, isworkflowactivity | Classe exécutée par le step |
| pluginassembly | name, version, isolationmode, sourcetype, packageid | Assembly, sandbox, package NuGet |
| serviceendpoint | name, contract, url, messageformat | Webhooks, Service Bus, Event Hub |
| customapi | uniquename, plugintypeid, bindingtype, boundentitylogicalname, isfunction, allowedcustomprocessingsteptype | Custom API liées à la table |
| workflow | name, category, mode, type, primaryentity, triggeroncreate, triggerondelete, triggeronupdateattributelist, createstage, updatestage, deletestage, runas, scope, statecode, clientdata, xaml, ismanaged | Workflows classiques, règles métier, cloud flows |
| processtrigger | processid, event, primaryentitytypecode, formid, scope | Portée des règles métier (Entité ou formulaire) |
| callbackregistration | entityname, message, filteringattributes, filterexpression, runas, scope | Abonnements réels des cloud flows Dataverse |
| plugintypestatistic | plugintypeid, averageexecutetimeinmilliseconds, executecount, failurecount, crashcount | Durées et taux d'échec pour les alertes de performance |
| solutioncomponent | componenttype, objectid, solutionid | Filtre par solution (29 workflow, 90 plugin type, 91 assembly, 92 step) |
| Metadata (RetrieveEntityRequest) | Attributes, SourceType, IsValidForUpdate | Liste des colonnes, colonnes calculées et rollup |

**Codes à connaître.**

- sdkmessageprocessingstep.stage : 10 PreValidation, 20 PreOperation, 30 MainOperation (Custom API uniquement), 40 PostOperation.
- sdkmessageprocessingstep.mode : 0 synchrone, 1 asynchrone.
- workflow.category : 0 workflow classique, 2 règle métier, 3 action, 4 BPF, 5 cloud flow, 6 desktop flow.
- workflow.mode : 0 arrière-plan, 1 temps réel. workflow.type : 1 définition, 2 activation (ne lire que les définitions activées).
- createstage / updatestage / deletestage : 20 avant l'opération, 40 après.

**Requête principale (FetchXML, steps d'une table et d'un message).**

```xml
<fetch>
  <entity name="sdkmessageprocessingstep">
    <attribute name="name" /><attribute name="stage" /><attribute name="mode" />
    <attribute name="rank" /><attribute name="filteringattributes" />
    <attribute name="statecode" /><attribute name="eventhandler" />
    <attribute name="impersonatinguserid" /><attribute name="asyncautodelete" />
    <link-entity name="sdkmessage" from="sdkmessageid" to="sdkmessageid" alias="msg">
      <attribute name="name" />
      <filter><condition attribute="name" operator="eq" value="Update" /></filter>
    </link-entity>
    <link-entity name="sdkmessagefilter" from="sdkmessagefilterid" to="sdkmessagefilterid" alias="flt">
      <filter><condition attribute="primaryobjecttypecode" operator="eq" value="account" /></filter>
    </link-entity>
    <order attribute="stage" /><order attribute="rank" />
  </entity>
</fetch>
```

**Lecture des cloud flows.** Deux sources croisées : callbackregistration donne l'abonnement réellement actif ; workflow.clientdata (JSON) donne le nom du flow, le déclencheur et ses paramètres. Dans le JSON, chercher le déclencheur dont l'operationId vaut SubscribeWebhookTrigger, puis les paramètres subscriptionRequest/message, subscriptionRequest/entityname, subscriptionRequest/filteringattributes, subscriptionRequest/filterexpression et subscriptionRequest/scope.

**Performance des requêtes.** Une requête par table système, en parallèle, avec pagination (5 000 lignes). Mise en cache par connexion ; bouton « Rafraîchir » pour invalider. Cible : moins de 10 secondes pour un environnement de 2 000 steps.

## Algorithme d'ordonnancement de la frise

La frise suit les étapes du pipeline d'événements Dataverse, puis le rang à l'intérieur de chaque étape. Tout ce qui est asynchrone part dans un couloir séparé, sans ordre garanti.

*Diagram: Ordre de la frise : par étape, puis par rang (frise du pipeline · 4 étapes synchrones, 1 couloir asynchrone)*

Tout ce qui est entre PreOperation et PostOperation synchrone partage la transaction : une exception là annule l'opération entière.

**Modèle interne : EventNode.**

| Propriété | Type | Exemple |
| --- | --- | --- |
| Id | Guid | id du step ou du workflow |
| Kind | enum | PluginStep, RealtimeWorkflow, BackgroundWorkflow, CloudFlow, BusinessRule, Webhook, CustomApiMain |
| Name | string | « Account – Update – CalculateCreditLimit » |
| Stage | int | 10, 20, 30, 40, ou 99 pour l'asynchrone |
| Mode | enum | Sync, Async |
| Rank | int | 1 à 2 147 483 647 |
| FilteringAttributes | liste | creditlimit, revenue (vide = toutes les colonnes) |
| Images | liste | PreImage(name, revenue) |
| RunAs | string | Utilisateur appelant, ou utilisateur impersonné |
| State | enum | Actif, Désactivé |
| IsManaged / Solution | bool / string | Managed, « Lifeways Core » |
| Writes | liste | Colonnes ou tables modifiées si connues (flows, workflows) |

**Règles de tri.**

1. Ordre des étapes : PreValidation (10), PreOperation (20), MainOperation (30, Custom API uniquement), PostOperation (40), puis le couloir asynchrone.
2. Dans une étape synchrone, tri par rang croissant. Les workflows temps réel sont aussi enregistrés comme steps : ils s'intercalent avec les plugins selon leur rang.
3. Rang identique dans la même étape : l'ordre n'est pas garanti par la plateforme. Les éléments sont affichés côte à côte avec un badge « ordre non déterministe » (alerte A03).
4. Règles métier de portée Entité : position exacte dans le pipeline à valider par un test (hypothèse de départ : avant les plugins PreOperation). En attendant, elles sont affichées dans un bandeau « Logique serveur déclarative ».
5. Couloir asynchrone : plugins async, workflows en arrière-plan, cloud flows, webhooks async. Affichage par rang pour la lisibilité, avec la mention « exécuté après le commit, ordre non garanti ».
6. Éléments désactivés : masqués par défaut, grisés si l'option est cochée.

**Transaction.** Un marqueur visuel sépare ce qui est dans la transaction de base de données (PreOperation, MainOperation, PostOperation synchrone) de ce qui est en dehors (PreValidation d'un appel de premier niveau, asynchrone). Une exception dans la zone transactionnelle annule toute l'opération ; l'info-bulle le rappelle.

**Opérations en cascade.** L'analyse statique ne voit pas qu'un plugin appelle service.Update() sur une autre table. La V2 ajoute un « mode observé » : lecture du Plugin Trace Log, regroupement par correlationId et depth, et affichage des pipelines enfants imbriqués sous l'élément qui les a déclenchés.

## Simulation « si je modifie le champ X »

L'utilisateur coche une ou plusieurs colonnes ; l'outil classe chaque élément de la frise en trois groupes : se déclenche, conditionnel, ne se déclenche pas (avec la raison).

**Entrées.**

- Table et message (Create, Update, Delete, SetState, Assign).
- Colonnes modifiées : liste avec recherche, nom d'affichage et nom logique.
- Option « l'appelant envoie toutes les colonnes » : simule une intégration qui renvoie l'enregistrement complet. La plateforme déclenche un step filtré dès que la colonne est présente dans la Target, même si sa valeur ne change pas.
- V2 : valeurs d'exemple pour évaluer les conditions des flows et des règles métier.

**Règles d'évaluation par type.**

| Type | Se déclenche si | Sinon |
| --- | --- | --- |
| Step de plugin, message Update | filteringattributes vide, ou intersection non vide avec les colonnes cochées | « Aucune colonne filtrée modifiée » |
| Step de plugin, Create ou Delete | Toujours (le filtrage ne s'applique pas) | – |
| Workflow classique (temps réel ou arrière-plan) | triggeronupdateattributelist contient une colonne cochée | « Hors liste de déclenchement » |
| Cloud flow | message de callbackregistration compatible et filteringattributes vide ou en intersection | « Message ou colonnes non concernés » |
| Cloud flow avec filterexpression | Badge « Conditionnel », l'expression OData est affichée | En V2 : évaluation sur les valeurs d'exemple |
| Règle métier (portée Entité) | Une condition du XAML lit une colonne cochée | « Conditions sur d'autres colonnes » |

Codes de message de callbackregistration à gérer : 1 Create, 2 Delete, 3 Update, 4 Create ou Update, 5 Create ou Delete, 6 Update ou Delete, 7 Create, Update ou Delete.

**Effet domino (seconde vague).** Quand un élément déclenché modifie lui-même des colonnes connues, ces colonnes alimentent une nouvelle vague de simulation.

1. Colonnes écrites lisibles statiquement : étapes « Mettre à jour l'enregistrement » du XAML des workflows, actions « Mettre à jour une ligne » du JSON des flows, actions « Définir la valeur » des règles métier.
2. Plugins : colonnes écrites inconnues par défaut. Le développeur peut les déclarer dans un fichier d'annotations local (JSON par plugin type) ; la V2 propose une détection par lecture de l'assembly.
3. Profondeur maximale affichée : 8 vagues, alignée sur la limite de profondeur par défaut de Dataverse. Au-delà : alerte de boucle (A01).

**Sortie.** Un arbre « vague 1 → vague 2 → … », un compteur (« 7 éléments déclenchés dont 4 synchrones ») et une estimation du temps synchrone cumulé à partir de plugintypestatistic. Le résultat est exportable comme le reste de l'analyse.

## Règles d'alerte

Le MVP embarque 10 règles, la V2 en ajoute 5. Chaque alerte indique l'élément concerné, la raison et une recommandation ; les seuils sont réglables et une alerte peut être ignorée pour un environnement donné.

| Code | Règle | Détection | Sévérité | Recommandation | Version |
| --- | --- | --- | --- | --- | --- |
| A01 | Boucle potentielle | Un élément déclenché sur la table X écrit dans X une colonne qui fait partie de son propre déclencheur (ou de celui d'un autre élément de la vague) ; ou une chaîne de simulation dépasse 8 vagues | Critique | Ajouter des filtering attributes, tester context.Depth, comparer avec la PreImage avant d'écrire | MVP |
| A02 | Step Update sans filtrage | message Update et filteringattributes vide | Élevée | Limiter aux colonnes réellement lues par le plugin | MVP |
| A03 | Rang en double | Deux éléments synchrones, même table, même message, même étape, même rang | Moyenne | Fixer des rangs distincts pour un ordre déterministe | MVP |
| A04 | Plugin synchrone lent | averageexecutetimeinmilliseconds au-dessus du seuil (2 000 ms par défaut) | Élevée | Passer en asynchrone ou alléger la logique ; le sandbox coupe à 2 minutes | MVP |
| A05 | Taux d'échec élevé | failurecount / executecount au-dessus de 5 % | Élevée | Consulter le Plugin Trace Log | MVP |
| A06 | Jobs asynchrones conservés | Step async avec asyncautodelete à false | Moyenne | Activer la suppression automatique pour limiter la table asyncoperation | MVP |
| A07 | Image complète | Pre ou Post image dont la liste attributes est vide (toutes les colonnes) | Moyenne | Lister uniquement les colonnes utiles | MVP |
| A08 | Appel externe synchrone | Step synchrone dont l'eventhandler est un serviceendpoint (webhook, Service Bus) | Élevée | Passer en asynchrone pour sortir l'appel de la transaction | MVP |
| A09 | Impersonation invalide | impersonatinguserid ou runas pointe vers un utilisateur désactivé ou supprimé | Élevée | Remplacer par un compte applicatif actif | MVP |
| A10 | Flow trop large | Cloud flow de scope Organisation sur Update sans filteringattributes ni filterexpression | Moyenne | Ajouter des colonnes de déclenchement ou une condition | MVP |
| A11 | Conflit d'écriture | Deux éléments de la même vague écrivent la même colonne | Élevée | Regrouper la logique ou fixer explicitement l'ordre | V2 |
| A12 | Plugin sur lecture | Step synchrone sur Retrieve ou RetrieveMultiple de la table | Élevée | Vérifier l'impact sur chaque vue et chaque formulaire | V2 |
| A13 | Couche non managée | Step ou workflow non managé dans un environnement où sa solution est managée | Moyenne | Supprimer la couche active, déployer via la solution | V2 |
| A14 | Workflow classique | Workflow en arrière-plan sur la table | Info | Envisager une migration vers Power Automate ou un plugin asynchrone | V2 |
| A15 | Élément inactif | Step, workflow ou flow désactivé présent dans une solution | Info | Nettoyer ou documenter la raison | V2 |

**Paramétrage.** Fichier settings.json dans le dossier de configuration XrmToolBox : seuils A04 et A05, liste des préfixes à ignorer (msdyn\_, adx\_, mspp\_), règles désactivées, alertes ignorées par environnement (identifiant de l'organisation + code + id de l'élément).

## Export documentation

L'export transforme une analyse en livrable : documentation technique, annexe d'audit ou pièce jointe d'un ticket.

| Format | Contenu | Usage type | Version |
| --- | --- | --- | --- |
| Markdown (.md) | En-tête (environnement, table, message, date), frise par étape, alertes, simulation | Wiki Azure DevOps, GitHub, README de solution | MVP |
| Excel (.xlsx) | Onglets Frise, Alertes, Simulation, Steps et images, Flows | Audit, revue avec un client, filtrage | MVP |
| Presse-papier | Résumé texte de la sélection courante | Coller dans un ticket ou un message Teams | MVP |
| HTML autonome | Rapport mis en forme, couleurs de sévérité, sans dépendance | Envoi par e-mail, archive d'audit | V2 |
| Mermaid | Diagramme de séquence du pipeline | Wiki Azure DevOps (rendu natif) | V2 |
| JSON | Modèle EventNode complet | Comparaison entre environnements, intégration CI | V2 |

**Export multi-tables (V2).** Sélection de plusieurs tables ou d'une solution entière ; un fichier par table plus un sommaire avec le nombre d'alertes par table.

**Comparaison d'environnements (V2).** Deux exports JSON (DEV et PROD) comparés : steps présents d'un seul côté, rangs différents, filtrage différent, état actif/désactivé divergent.

**Exemple de sortie Markdown.**

```markdown
# Pipeline – account / Update
Environnement : contoso-prod · Généré le 2026-12-16 par Pipeline Inspector 1.0

## PreOperation (20) – dans la transaction
| Rang | Type | Nom | Filtrage | Run as |
|---|---|---|---|---|
| 1 | Plugin | Contoso.Plugins.Account.ValidateVat | vatnumber | Appelant |
| 1 | Workflow temps réel | Recalcul du segment | revenue | Propriétaire |

## Alertes
- A03 (Moyenne) Rang en double en PreOperation : ValidateVat et Recalcul du segment.
```

## Écrans et UX

Un seul écran principal en trois colonnes, avec un panneau du bas à onglets. Objectif : répondre à la question en moins de 3 clics après connexion.

**Barre d'outils (haut).** Charger les données · Rafraîchir · Table (liste avec recherche) · Message · Solution · cases « Inclure désactivés » et « Inclure Microsoft » · Exporter ▾ · Paramètres · Aide.

**Colonne gauche : navigation.** Arbre table → messages ayant au moins un élément, avec un compteur et une pastille de la sévérité maximale. Permet de repérer d'un coup d'œil les tables « chargées ».

**Colonne centrale : la frise.**

- Couloirs horizontaux : PreValidation, PreOperation, MainOperation (si Custom API), Opération de la plateforme (repère fixe), PostOperation, puis un séparateur « Commit » et le couloir Asynchrone.
- Une carte par élément : icône du type (plugin, workflow, flow, règle métier, webhook), nom court, rang, colonnes filtrées tronquées, badges (images, impersonation, managed, alerte).
- Couleur de bordure selon la sévérité maximale de l'élément ; grisé si désactivé.
- Vue alternative « Tableau » (DataGridView triable) pour les tables avec plus de 30 éléments.

**Colonne droite : détails.** Propriétés complètes de l'élément sélectionné : assembly et version, classe, configuration (non sécurisée uniquement), images et leurs colonnes, statistiques d'exécution, solutions qui le contiennent, liens « Ouvrir dans le maker portal » et « Ouvrir dans Plugin Registration ».

**Panneau du bas (onglets).**

1. Alertes : liste triable, double-clic = sélection de l'élément dans la frise, bouton « Ignorer ».
2. Simulation : liste de colonnes à cocher, bouton « Simuler », arbre des vagues ; les cartes non déclenchées s'estompent dans la frise.
3. Journal : requêtes exécutées et durées, utile pour le support.

**Principes.**

- Chargement asynchrone via WorkAsync avec barre de progression et annulation.
- Raccourcis : Ctrl+F recherche dans la frise, F5 rafraîchir, Ctrl+E export.
- Thème clair/sombre suivant XrmToolBox ; textes en anglais par défaut, ressources .resx pour le français.
- Mémorisation de la dernière table et du dernier message par connexion.

## Architecture technique C#

Deux projets : un cœur métier testable sans XrmToolBox, et une couche d'interface qui l'héberge. Le cœur ne dépend que de IOrganizationService.

**Cible et dépendances.**

- .NET Framework 4.8, package NuGet XrmToolBox (PluginControlBase, WorkAsync, interfaces IGitHubPlugin et IHelpPlugin).
- Microsoft.CrmSdk.CoreAssemblies et Newtonsoft.Json : déjà fournis par XrmToolBox, ne pas les embarquer.
- Excel : ClosedXML (licence MIT). Point de vigilance : conflits de version de DocumentFormat.OpenXml avec d'autres outils ; isoler les DLL dans un sous-dossier du plugin et tester avec les outils les plus installés.

**Structure de la solution.**

```text
PipelineInspector.sln
├─ PipelineInspector.Core/            (aucune référence WinForms)
│  ├─ Model/          EventNode, EventGraph, Alert, SimulationResult
│  ├─ Readers/        IEventSourceReader + PluginStepReader, WorkflowReader,
│  │                  CloudFlowReader, BusinessRuleReader, StatisticsReader
│  ├─ Parsing/        WorkflowXamlParser, FlowClientDataParser
│  ├─ Engine/         EventGraphBuilder, PipelineOrderer, SimulationEngine
│  ├─ Rules/          IAlertRule, RuleEngine, A01LoopRule … A15InactiveRule
│  └─ Export/         IExporter, MarkdownExporter, ExcelExporter, JsonExporter
├─ PipelineInspector.XTB/             (le plugin XrmToolBox)
│  ├─ PipelineInspectorPlugin.cs      (métadonnées MEF : nom, icônes, couleurs)
│  ├─ PipelineInspectorControl.cs     (PluginControlBase)
│  └─ Controls/       TimelineControl, DetailsPanel, AlertsGrid, SimulationPanel
└─ PipelineInspector.Tests/           (xUnit, jeux de données JSON capturés)
```

**Contrats principaux.**

```csharp
public interface IEventSourceReader
{
    string SourceName { get; }
    IEnumerable<EventNode> Read(IOrganizationService service, PipelineQuery query, CancellationToken ct);
}

public interface IAlertRule
{
    string Code { get; }            // "A01"
    Severity DefaultSeverity { get; }
    IEnumerable<Alert> Evaluate(EventGraph graph, RuleSettings settings);
}

public interface IExporter
{
    string Format { get; }          // "md", "xlsx", "json"
    void Export(EventGraph graph, IReadOnlyList<Alert> alerts, SimulationResult simulation, Stream output);
}
```

**Flux d'exécution.** L'utilisateur choisit table et message → les lecteurs interrogent Dataverse en parallèle → EventGraphBuilder fusionne et dédoublonne (un workflow temps réel apparaît à la fois dans workflow et dans sdkmessageprocessingstep) → PipelineOrderer trie → RuleEngine évalue les alertes → l'interface affiche ; la simulation et l'export réutilisent le même EventGraph sans nouvel appel réseau.

**Extensibilité.** Nouvelle source ou nouvelle règle = une classe qui implémente l'interface, découverte par réflexion au démarrage. C'est ce qui rend les contributions externes simples sur GitHub.

## Roadmap, tests, publication et limites

Un MVP publiable en environ 6 semaines à temps partiel, puis une V2 guidée par les retours de la communauté. Les durées sont des estimations.

**Phases.**

1. Fondations (semaines 1–2) : structure de solution, lecteurs plugins et workflows, modèle EventNode, frise en vue Tableau.
2. Frise visuelle et flows (semaines 3–4) : TimelineControl, lecteur cloud flows (callbackregistration + clientdata), panneau de détails, règles métier en bandeau.
3. Alertes, simulation et export (semaines 5–6) : 10 règles MVP, simulation vague 1 et domino sur workflows et flows, export Markdown et Excel.
4. Publication MVP : package NuGet, page GitHub, article et vidéo courte.
5. V2 : mode observé (Plugin Trace Log), 5 règles supplémentaires, HTML, Mermaid, JSON, comparaison d'environnements, JavaScript de formulaire, annotations des colonnes écrites par les plugins.

**Stratégie de test.**

- Tests unitaires du cœur (xUnit) sur des jeux de données JSON capturés depuis de vrais environnements, anonymisés.
- Un environnement de démonstration avec des cas pièges volontaires : rang en double, boucle workflow → Update, flow sans filtre, step async sans suppression automatique, impersonation vers un utilisateur désactivé.
- Test expérimental pour valider la position des règles métier de portée Entité dans le pipeline (plugins PreOperation et PostOperation qui tracent l'ordre).
- Compatibilité on-premises 9.x : ni cloud flows ni callbackregistration ; les lecteurs concernés se désactivent proprement avec un message.
- Volumétrie : environnement d'au moins 2 000 steps, cible de chargement sous 10 secondes.

**Publication.**

- Code source sur GitHub sous licence MIT, avec README illustré de GIF, modèles d'issues et guide de contribution (comment ajouter une règle).
- Package NuGet tagué pour XrmToolBox, en suivant la procédure de publication officielle de XrmToolBox (à relire au moment de publier).
- Lancement : article de blog sur ton site, post LinkedIn avec une capture de la frise, démo dans un user group Power Platform.
- Versionnement au format XrmToolBox (année.mois.jour.build) et notes de version dans le package.

**Limites connues.**

- Analyse statique : les écritures faites par le code des plugins ne sont pas visibles sans annotations ou sans le mode observé.
- Les conditions internes des flows et des workflows (branches) ne sont pas évaluées en MVP.
- Les configurations sécurisées des steps ne sont jamais lues ni affichées.

**Questions ouvertes.**

- [ ] Position exacte des règles métier de portée Entité dans le pipeline serveur.
- [x] Droits : le rôle **System Administrator** est requis. L'outil vérifie le rôle à la connexion et affiche un avertissement si l'utilisateur ne l'a pas.
- [x] Cloud flows hors solution : ils sont **toujours inclus** (lecture directe de workflow et callbackregistration, sans passer par solutioncomponent). Le filtre « Solution » ne fait que marquer les éléments ; il n'en masque aucun qui s'exécute réellement, sinon la frise serait fausse.
- [ ] Nom définitif du plugin (vérifier qu'aucun outil de la Tool Library ne porte déjà « Pipeline Inspector »).

**Périmètre de développement.** Le projet est développé en une seule fois : toutes les fonctionnalités marquées MVP et V2 font partie de la livraison.

## Sources

- [Synchronous Event Order Editor (NuGet)](https://www.nuget.org/packages/MsCrmTools.SynchronousEventOrderEditor)
- [Plugin Steps Viewer (NuGet)](https://www.nuget.org/packages/mho.PluginStepsViewer)
- [FlowEventExplorer (NuGet)](https://www.nuget.org/packages/FlowEventExplorer)
- [Plugin Dependency Graph (NuGet)](https://packages.nuget.org/packages/XrmToolSuite.PluginDependencyGraph)
- [Event framework, Microsoft Learn](https://learn.microsoft.com/power-apps/developer/data-platform/event-framework)
- [Workflow or Plugin: which one will run first?](https://itaintboring.com/?p=1419)
