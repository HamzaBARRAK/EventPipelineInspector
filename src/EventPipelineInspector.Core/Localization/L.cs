using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using EventPipelineInspector.Core.Model;

namespace EventPipelineInspector.Core.Localization
{
    /// <summary>
    /// Texts of the tool: English by default, French only when chosen in the settings.
    /// Keys are listed in <see cref="Texts"/> and <see cref="UiTexts"/>.
    /// </summary>
    public static partial class L
    {
        private static Dictionary<string, (string En, string Fr)> table;

        /// <summary>"fr" for French; anything else (null included) = English.</summary>
        public static string Language { get; set; }

        public static bool IsFrench => string.Equals(Language, "fr", StringComparison.OrdinalIgnoreCase);

        public static string T(string key)
        {
            if (table == null)
            {
                var t = new Dictionary<string, (string, string)>(StringComparer.Ordinal);
                foreach (var (k, en, fr) in Texts) t[k] = (en, fr);
                foreach (var (k, en, fr) in UiTexts) t[k] = (en, fr);
                table = t;
            }
            return table.TryGetValue(key, out var v) ? (IsFrench ? v.Fr : v.En) : key;
        }

        public static string Kind(EventKind kind) => T("Kind." + kind);
        public static string Severity(Severity severity) => T("Severity." + severity);
        public static string State(NodeState state) => T("State." + state);

        private static readonly (string Key, string En, string Fr)[] Texts =
        {
            // Kinds
            ("Kind.PluginStep", "Plugin", "Plugin"),
            ("Kind.RealtimeWorkflow", "Real-time workflow", "Workflow temps réel"),
            ("Kind.BackgroundWorkflow", "Background workflow", "Workflow en arrière-plan"),
            ("Kind.CloudFlow", "Cloud flow", "Cloud flow"),
            ("Kind.BusinessRule", "Business rule", "Règle métier"),
            ("Kind.Webhook", "Webhook", "Webhook"),
            ("Kind.ServiceEndpoint", "Service endpoint", "Service endpoint"),
            ("Kind.CustomApiMain", "Custom API", "Custom API"),
            ("Kind.CalculatedColumn", "Calculated column", "Colonne calculée"),
            ("Kind.RollupColumn", "Rollup column", "Colonne cumulative"),
            ("Kind.DuplicateDetectionRule", "Duplicate detection", "Détection de doublons"),
            ("Kind.Sla", "SLA", "SLA"),
            ("Kind.RoutingRule", "Routing rule", "Règle d'acheminement"),
            ("Kind.FormScript", "Form script", "Script de formulaire"),

            ("Severity.Info", "Info", "Info"),
            ("Severity.Medium", "Medium", "Moyenne"),
            ("Severity.High", "High", "Élevée"),
            ("Severity.Critical", "Critical", "Critique"),
            ("State.Active", "Active", "Actif"),
            ("State.Disabled", "Disabled", "Désactivé"),

            ("Outcome.Triggered", "Triggered", "Se déclenche"),
            ("Outcome.Conditional", "Conditional", "Conditionnel"),
            ("Outcome.NotTriggered", "Not triggered", "Ne se déclenche pas"),

            // Run as / scope
            ("RunAs.Caller", "Calling user", "Appelant"),
            ("RunAs.Owner", "Owner", "Propriétaire"),
            ("RunAs.TriggeringUser", "Triggering user", "Utilisateur déclencheur"),
            ("RunAs.RecordOwner", "Record owner", "Propriétaire de la ligne"),
            ("RunAs.ModifyingUser", "Modifying user", "Utilisateur modificateur"),
            ("RunAs.FlowOwner", "Flow owner", "Propriétaire du flow"),
            ("Scope.User", "User", "Utilisateur"),
            ("Scope.BusinessUnit", "Business unit", "Division"),
            ("Scope.ParentChild", "Parent: child business units", "Division parente et enfants"),
            ("Scope.Organization", "Organization", "Organisation"),
            ("Scope.Entity", "Entity", "Entité"),
            ("Scope.Form", "Form", "Formulaire"),

            // Details
            ("Detail.CustomActivities", "Custom workflow activities", "Activités de workflow personnalisées"),
            ("Detail.ChildWorkflows", "Child workflows started", "Workflows enfants démarrés"),
            ("Detail.XamlNotParsed", "XAML could not be read: written columns unknown.", "XAML illisible : colonnes écrites inconnues."),
            ("Detail.TriggerConditions", "Trigger conditions", "Conditions de déclenchement"),
            ("Detail.MatchingEntity", "Matching table", "Table comparée"),
            ("Detail.Default", "Default", "Par défaut"),
            ("Detail.ApplicableFrom", "Applicable from", "Applicable à partir de"),
            ("Detail.RoutingRule", "Applied when a case is routed (ApplyRoutingRule).", "Appliquée lors de l'acheminement d'une requête (ApplyRoutingRule)."),
            ("Detail.Form", "Form", "Formulaire"),
            ("Detail.Library", "Library", "Bibliothèque"),
            ("Detail.Calculated", "Calculated on read: never stored, no pipeline event.", "Calculée à la lecture : jamais stockée, aucun événement de pipeline."),
            ("Detail.Rollup", "Recalculated by a scheduled system job (default every 12 h) or on demand.", "Recalculée par un job système planifié (12 h par défaut) ou à la demande."),
            ("Detail.Formula", "Power Fx formula column, calculated on read.", "Colonne formule Power Fx, calculée à la lecture."),
            ("Detail.ScanCreate", "The assembly calls IOrganizationService.Create.", "L'assembly appelle IOrganizationService.Create."),
            ("Detail.ScanCalls", "Service calls found in the assembly", "Appels de service trouvés dans l'assembly"),
            ("BusinessRule.PositionHypothesis", "Exact position in the server pipeline to be confirmed (hypothesis: before PreOperation plugins).", "Position exacte dans le pipeline serveur à confirmer (hypothèse : avant les plugins PreOperation)."),

            ("Flow.UnmatchedSubscription", "Dataverse subscription {0} (created by {1})", "Abonnement Dataverse {0} (créé par {1})"),
            ("Flow.UnmatchedDetail", "Active subscription (callbackregistration) whose flow definition is not in the workflow table: flow created outside a solution or not shared. It runs: it is kept in the timeline.", "Abonnement actif (callbackregistration) dont la définition de flow n'est pas dans la table workflow : flow créé hors solution ou non partagé. Il s'exécute : il reste dans la frise."),

            ("Warning.OnPremNoFlows", "On-premises version: cloud flows and callbackregistration are not available.", "Version on-premises : cloud flows et callbackregistration non disponibles."),
            ("Warning.NotAdmin", "The connected user does not have the System Administrator role: some tables (callbackregistration, plugintypestatistic, other users' flows) may be incomplete.", "L'utilisateur connecté n'a pas le rôle Administrateur système : certaines tables (callbackregistration, plugintypestatistic, flows des autres utilisateurs) peuvent être incomplètes."),
            ("Warning.ImplicitUpdate", "Assign and SetState requests also run the Update steps (ownerid / statecode in the Target); they are shown with the \"via Update\" mention.", "Les requêtes Assign et SetState exécutent aussi les steps Update (ownerid / statecode dans la Target) ; ils sont affichés avec la mention « via Update »."),

            // Lanes and filters
            ("Lane.InTransaction", "in the transaction", "dans la transaction"),
            ("Lane.OutsideTransaction", "outside the transaction for a top-level call", "hors transaction pour un appel de premier niveau"),
            ("Lane.Async", "Asynchronous", "Asynchrone"),
            ("Lane.AsyncNote", "runs after the commit, order not guaranteed", "exécuté après le commit, ordre non garanti"),
            ("Lane.Declarative", "Server-side declarative logic (entity-scope business rules)", "Logique serveur déclarative (règles métier de portée Entité)"),
            ("Lane.Informational", "Informational (calculated columns, rollups, duplicate detection, SLA, routing)", "Informatif (colonnes calculées, cumulatives, doublons, SLA, acheminement)"),
            ("Lane.Client", "Client side (form JavaScript, form-scope business rules)", "Côté client (JavaScript de formulaire, règles métier de formulaire)"),
            ("Filter.All", "all columns", "toutes les colonnes"),
            ("Filter.Via", "via", "via"),
            ("Writes.Unknown", "unknown (plugin code)", "inconnu (code du plugin)"),
            ("Writes.Heuristic", "detected in the assembly", "détecté dans l'assembly"),
            ("Badge.NonDeterministic", "non deterministic order", "ordre non déterministe"),

            // Columns
            ("Col.Rank", "Rank", "Rang"),
            ("Col.Type", "Type", "Type"),
            ("Col.Name", "Name", "Nom"),
            ("Col.Filter", "Filtering", "Filtrage"),
            ("Col.RunAs", "Run as", "Run as"),
            ("Col.Images", "Images", "Images"),
            ("Col.Writes", "Writes", "Écritures"),
            ("Col.State", "State", "État"),
            ("Col.Lane", "Lane", "Couloir"),
            ("Col.Stage", "Stage", "Étape"),
            ("Col.Mode", "Mode", "Mode"),
            ("Col.Managed", "Managed", "Managé"),
            ("Col.Solutions", "Solutions", "Solutions"),
            ("Col.Duration", "Avg duration", "Durée moyenne"),
            ("Col.Executions", "Executions", "Exécutions"),
            ("Col.Failures", "Failures", "Échecs"),
            ("Col.Code", "Code", "Code"),
            ("Col.Severity", "Severity", "Sévérité"),
            ("Col.Title", "Rule", "Règle"),
            ("Col.Reason", "Reason", "Raison"),
            ("Col.Recommendation", "Recommendation", "Recommandation"),
            ("Col.Ignored", "Ignored", "Ignorée"),
            ("Col.Table", "Table", "Table"),
            ("Col.Message", "Message", "Message"),
            ("Col.Outcome", "Result", "Résultat"),
            ("Col.Subscription", "Subscription confirmed", "Abonnement confirmé"),
            ("Col.OutsideSolution", "Outside solution", "Hors solution"),
            ("Col.Elements", "Elements", "Éléments"),
            ("Col.Difference", "Difference", "Différence"),

            // Exports
            ("Export.Header", "Environment: {0} · Generated on {1} by Event Pipeline Inspector {2}", "Environnement : {0} · Généré le {1} par Event Pipeline Inspector {2}"),
            ("Export.Alerts", "Alerts", "Alertes"),
            ("Export.NoAlert", "No alert.", "Aucune alerte."),
            ("Export.Simulation", "Simulation", "Simulation"),
            ("Export.ChangedColumns", "Modified columns", "Colonnes modifiées"),
            ("Export.Wave", "Wave", "Vague"),
            ("Export.Clipboard", "Copy summary to clipboard", "Copier le résumé dans le presse-papier"),
            ("Export.IndexTitle", "Event Pipeline Inspector – summary", "Event Pipeline Inspector – sommaire"),
            ("Export.GeneratedOn", "Generated on", "Généré le"),
            ("Export.TotalAlerts", "Alerts", "Alertes"),
            ("Sheet.Timeline", "Timeline", "Frise"),
            ("Sheet.Alerts", "Alerts", "Alertes"),
            ("Sheet.Simulation", "Simulation", "Simulation"),
            ("Sheet.Steps", "Steps and images", "Steps et images"),
            ("Sheet.Flows", "Flows", "Flows"),

            // Simulation
            ("Sim.Disabled", "Disabled", "Désactivé"),
            ("Sim.ImplicitNotMatched", "{0} step: runs only when {1} is in the Target", "Step {0} : ne s'exécute que si {1} est dans la Target"),
            ("Sim.NoFilterForMessage", "Filtering does not apply to this message", "Le filtrage ne s'applique pas à ce message"),
            ("Sim.NoFilteredColumn", "No filtered column modified", "Aucune colonne filtrée modifiée"),
            ("Sim.WorkflowMessage", "Workflow triggered by this message", "Workflow déclenché par ce message"),
            ("Sim.NotInTriggerList", "Not in the trigger list", "Hors liste de déclenchement"),
            ("Sim.FlowNotConcerned", "Message or columns not concerned", "Message ou colonnes non concernés"),
            ("Sim.FlowMessage", "Flow subscribed to this message", "Flow abonné à ce message"),
            ("Sim.FilterTrue", "filter {0} true for the sample values", "filtre {0} vrai pour les valeurs d'exemple"),
            ("Sim.FilterFalse", "Filter {0} false for the sample values", "Filtre {0} faux pour les valeurs d'exemple"),
            ("Sim.FilterConditional", "Depends on the filter {0}", "Dépend du filtre {0}"),
            ("Sim.TriggerConditions", "Depends on the flow trigger conditions: {0}", "Dépend des conditions de déclenchement du flow : {0}"),
            ("Sim.TriggerConditionTrue", "trigger conditions true for the sample values ({0})", "conditions de déclenchement vraies pour les valeurs d'exemple ({0})"),
            ("Sim.TriggerConditionFalse", "Trigger conditions false for the sample values: {0}", "Conditions de déclenchement fausses pour les valeurs d'exemple : {0}"),
            ("Sim.IfPrefix", "if", "si"),
            ("Sim.WrittenBy","written by {0}", "écrite par {0}"),
            ("Sim.WrittenIf", "written by {0} if {1}", "écrite par {0} si {1}"),
            ("Sim.TargetChangedIf", "may add {0} to the Target (condition)", "peut ajouter {0} à la Target (condition)"),
            ("Sim.MatchedConditional", "Columns {0} {1}", "Colonnes {0} {1}"),
            ("Sim.UpdateConditional", "the Update only happens under a condition", "l'Update n'a lieu que sous condition"),
            ("Sim.WaveConditional", "this wave only happens under a condition", "cette vague n'a lieu que sous condition"),
            ("Sim.UnknownWritesMayTrigger", "May be triggered by the unknown writes of {0}", "Peut être déclenché par les écritures inconnues de {0}"),
            ("Sim.UnknownWritesAssumed", "Pessimistic hypothesis: the writes of these elements are unknown and may trigger filtered elements (shown as conditional). Declare them in the annotations file to remove the doubt:", "Hypothèse pessimiste : les écritures de ces éléments sont inconnues et peuvent déclencher des éléments filtrés (affichés conditionnels). Déclarez-les dans le fichier d'annotations pour lever le doute :"),
            ("Sim.ExternalWrites", "External systems called by webhook / service endpoint may write back to Dataverse (new operation, outside this chain); declare their writes in the annotations file:", "Les systèmes externes appelés par webhook / service endpoint peuvent réécrire dans Dataverse (nouvelle opération, hors de cette chaîne) ; déclarez leurs écritures dans le fichier d'annotations :"),
            ("Sim.LoopGuarded", "Some elements of the loop test context.Depth or compare with the PreImage: the loop is probably stopped.", "Des éléments de la boucle testent context.Depth ou comparent avec la PreImage : la boucle est probablement arrêtée."),
            ("Sim.CascadeReason", "cascade {2} of relationship {0} from {1}", "cascade {2} de la relation {0} depuis {1}"),
            ("Sim.CascadeRestrict", "Deleting {0} is refused while related {1} records exist (relationship {2}, Restrict).", "La suppression de {0} est refusée tant que des lignes {1} liées existent (relation {2}, Restrict)."),
            ("Sim.NoSubscription", "no active subscription found (flow possibly off)", "aucun abonnement actif trouvé (flow peut-être arrêté)"),
            ("Sim.BusinessRuleAlways", "Evaluated at each save", "Évaluée à chaque enregistrement"),
            ("Sim.BusinessRuleOther", "Conditions on other columns", "Conditions sur d'autres colonnes"),
            ("Sim.CalculatedOther", "Formula does not use the modified columns", "La formule n'utilise pas les colonnes modifiées"),
            ("Sim.DuplicateDetection", "Evaluated when duplicate detection is enabled", "Évaluée si la détection de doublons est activée"),
            ("Sim.DuplicateOther", "Rule on other columns", "Règle sur d'autres colonnes"),
            ("Sim.Informational", "Informational", "Informatif"),
            ("Sim.AllColumns", "No filtering: every column", "Aucun filtrage : toutes les colonnes"),
            ("Sim.Matched", "Modified columns: {0}", "Colonnes modifiées : {0}"),
            ("Sim.CallerSendsAll", "Filtered column present in the Target (the caller sends every column)", "Colonne filtrée présente dans la Target (l'appelant envoie toutes les colonnes)"),
            ("Sim.AllColumnsOption", "the caller sends every column", "l'appelant envoie toutes les colonnes"),
            ("Sim.AllColumnsCheckbox", "The caller sends every column", "L'appelant envoie toutes les colonnes"),
            ("Sim.TargetChanged", "adds {0} to the Target", "ajoute {0} à la Target"),
            ("Sim.DepthLimit", "The chain exceeds {0} waves (Dataverse depth limit): potential loop.", "La chaîne dépasse {0} vagues (limite de profondeur Dataverse) : boucle potentielle."),
            ("Sim.LoopDetected", "Loop: {0} / {1} is triggered again with the same columns ({2}).", "Boucle : {0} / {1} est redéclenché avec les mêmes colonnes ({2})."),
            ("Sim.UnknownPluginWrites", "Columns written by plugins are unknown unless declared in the annotations file or detected in the assembly.", "Les colonnes écrites par les plugins sont inconnues sauf déclaration dans le fichier d'annotations ou détection dans l'assembly."),
            ("Sim.Summary", "{0} elements triggered including {1} synchronous · estimated synchronous time {2} ms", "{0} éléments déclenchés dont {1} synchrones · temps synchrone estimé {2} ms"),
            ("Sim.UnknownDurations", "({0} without statistics)", "({0} sans statistiques)"),

            // Rules
            ("A01.Title", "Potential loop", "Boucle potentielle"),
            ("A01.ReasonSelf", "{0} writes {1}, which is part of its own trigger.", "{0} écrit {1}, qui fait partie de son propre déclencheur."),
            ("A01.ReasonCycle", "{0} and {1} re-trigger each other ({2}).", "{0} et {1} se redéclenchent mutuellement ({2})."),
            ("A01.ReasonDepth", "The simulation chain exceeds {0} waves: {1}.", "La chaîne de simulation dépasse {0} vagues : {1}."),
            ("A01.ReasonSimulation", "The simulation loops on: {0}.", "La simulation boucle sur : {0}."),
            ("A01.Guarded", "(guarded: the code tests context.Depth or compares with the PreImage)", "(protégé : le code teste context.Depth ou compare avec la PreImage)"),
            ("A01.Conditional", "(the writes only happen under a condition)", "(les écritures n'ont lieu que sous condition)"),
            ("A01.Recommendation", "Add filtering attributes, test context.Depth, compare with the PreImage before writing.", "Ajouter des filtering attributes, tester context.Depth, comparer avec la PreImage avant d'écrire."),
            ("A02.Title", "Update step without filtering", "Step Update sans filtrage"),
            ("A02.Reason", "{0} ({1}) runs on every Update, whatever the modified columns.", "{0} ({1}) s'exécute à chaque Update, quelles que soient les colonnes modifiées."),
            ("A02.Recommendation", "Limit to the columns really read by the plugin.", "Limiter aux colonnes réellement lues par le plugin."),
            ("A03.Title", "Duplicate rank", "Rang en double"),
            ("A03.Reason", "Same rank in {0} (rank {1}): {2}.", "Rang en double en {0} (rang {1}) : {2}."),
            ("A03.Recommendation", "Set distinct ranks for a deterministic order.", "Fixer des rangs distincts pour un ordre déterministe."),
            ("A04.Title", "Slow synchronous plugin", "Plugin synchrone lent"),
            ("A04.Reason", "{0}: average {1} ms (threshold {2} ms).", "{0} : moyenne {1} ms (seuil {2} ms)."),
            ("A04.Recommendation", "Move to asynchronous or lighten the logic; the sandbox stops after 2 minutes.", "Passer en asynchrone ou alléger la logique ; le sandbox coupe à 2 minutes."),
            ("A05.Title", "High failure rate", "Taux d'échec élevé"),
            ("A05.Reason", "{0}: {1} % failures ({2} / {3}).", "{0} : {1} % d'échecs ({2} / {3})."),
            ("A05.Recommendation", "Check the Plugin Trace Log.", "Consulter le Plugin Trace Log."),
            ("A06.Title", "Async jobs kept", "Jobs asynchrones conservés"),
            ("A06.Reason", "{0}: asynchronous step without automatic deletion of successful jobs.", "{0} : step asynchrone sans suppression automatique des jobs réussis."),
            ("A06.Recommendation", "Enable automatic deletion to limit the asyncoperation table.", "Activer la suppression automatique pour limiter la table asyncoperation."),
            ("A07.Title", "Full image", "Image complète"),
            ("A07.Reason", "{0}: {1} \"{2}\" contains every column.", "{0} : {1} « {2} » contient toutes les colonnes."),
            ("A07.Recommendation", "List only the useful columns.", "Lister uniquement les colonnes utiles."),
            ("A08.Title", "Synchronous external call", "Appel externe synchrone"),
            ("A08.Reason", "{0}: synchronous call to {1} {2} inside the transaction.", "{0} : appel synchrone vers {1} {2} dans la transaction."),
            ("A08.Recommendation", "Move to asynchronous to take the call out of the transaction.", "Passer en asynchrone pour sortir l'appel de la transaction."),
            ("A09.Title", "Invalid impersonation", "Impersonation invalide"),
            ("A09.Reason", "{0} runs as {1}, a disabled or deleted user.", "{0} s'exécute sous {1}, utilisateur désactivé ou supprimé."),
            ("A09.Recommendation", "Replace with an active application user.", "Remplacer par un compte applicatif actif."),
            ("A10.Title", "Flow too wide", "Flow trop large"),
            ("A10.Reason", "{0}: organization-wide flow on Update without filtering columns nor filter expression.", "{0} : flow de portée Organisation sur Update sans colonnes de déclenchement ni filtre."),
            ("A10.Recommendation", "Add trigger columns or a filter condition.", "Ajouter des colonnes de déclenchement ou une condition."),
            ("A11.Title", "Write conflict", "Conflit d'écriture"),
            ("A11.Reason", "Column {0} is written by: {1}.", "La colonne {0} est écrite par : {1}."),
            ("A11.Recommendation", "Group the logic or set the order explicitly.", "Regrouper la logique ou fixer explicitement l'ordre."),
            ("A12.Title", "Plugin on read", "Plugin sur lecture"),
            ("A12.Reason", "{0}: synchronous step on {1}.", "{0} : step synchrone sur {1}."),
            ("A12.Recommendation", "Check the impact on every view and every form.", "Vérifier l'impact sur chaque vue et chaque formulaire."),
            ("A13.Title", "Unmanaged layer", "Couche non managée"),
            ("A13.Reason", "{0}: unmanaged (Active) layer on top of the managed solution {1}.", "{0} : couche non managée (Active) au-dessus de la solution managée {1}."),
            ("A13.Recommendation", "Remove the active layer, deploy through the solution.", "Supprimer la couche active, déployer via la solution."),
            ("A14.Title", "Classic workflow", "Workflow classique"),
            ("A14.Reason", "{0}: classic background workflow.", "{0} : workflow classique en arrière-plan."),
            ("A14.Recommendation", "Consider a migration to Power Automate or an asynchronous plugin.", "Envisager une migration vers Power Automate ou un plugin asynchrone."),
            ("A15.Title", "Inactive element", "Élément inactif"),
            ("A15.Reason", "{0} is disabled but still in: {1}.", "{0} est désactivé mais toujours présent dans : {1}."),
            ("A15.Recommendation", "Clean up or document the reason.", "Nettoyer ou documenter la raison."),

            // Comparison
            ("Compare.Title", "Environment comparison", "Comparaison d'environnements"),
            ("Compare.Summary", "{0} elements compared, {1} differences.", "{0} éléments comparés, {1} différences."),
            ("Diff.OnlyInSource", "Only in source", "Uniquement dans la source"),
            ("Diff.OnlyInTarget", "Only in target", "Uniquement dans la cible"),
            ("Diff.Rank", "Different rank", "Rang différent"),
            ("Diff.Stage", "Different stage", "Étape différente"),
            ("Diff.Mode", "Different mode", "Mode différent"),
            ("Diff.Filtering", "Different filtering", "Filtrage différent"),
            ("Diff.State", "Different state", "État différent"),
            ("Diff.Images", "Different images", "Images différentes"),
            ("Diff.RunAs", "Different impersonation", "Impersonation différente"),
            ("Diff.Version", "Different assembly version", "Version d'assembly différente"),
        };
    }
}
