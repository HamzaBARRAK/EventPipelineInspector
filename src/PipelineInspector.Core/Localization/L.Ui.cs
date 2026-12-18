namespace PipelineInspector.Core.Localization
{
    public static partial class L
    {
        /// <summary>Texts of the XrmToolBox user interface.</summary>
        private static readonly (string Key, string En, string Fr)[] UiTexts =
        {
            // Toolbar
            ("Ui.Load", "Load data", "Charger les données"),
            ("Ui.LoadTip", "Read plugins, workflows, flows and business rules of the environment (once per connection)", "Lire plugins, workflows, flows et règles métier de l'environnement (une fois par connexion)"),
            ("Ui.Refresh", "Refresh", "Rafraîchir"),
            ("Ui.RefreshTip", "Invalidate the cache and reload the environment", "Invalider le cache et recharger l'environnement"),
            ("Ui.Solution", "Solution", "Solution"),
            ("Ui.AllSolutions", "(all solutions)", "(toutes les solutions)"),
            ("Ui.RestrictSolution", "Only this solution", "Uniquement cette solution"),
            ("Ui.RestrictSolutionTip", "By default a solution only flags its elements: everything that runs stays visible, including elements outside any solution.", "Par défaut une solution ne fait que marquer ses éléments : tout ce qui s'exécute reste visible, y compris les éléments hors solution."),
            ("Ui.IncludeDisabled", "Include disabled", "Inclure désactivés"),
            ("Ui.IncludeMicrosoft", "Include Microsoft", "Inclure Microsoft"),
            ("Ui.Search", "Search", "Rechercher"),
            ("Ui.TableView", "Table view", "Vue tableau"),
            ("Ui.TimelineView", "Timeline view", "Vue frise"),
            ("Ui.Export", "Export", "Exporter"),
            ("Ui.MultiExport", "Multi-table export", "Export multi-tables"),
            ("Ui.SaveSnapshot", "Save environment (JSON)", "Enregistrer l'environnement (JSON)"),
            ("Ui.OpenSnapshot", "Open an environment (JSON)", "Ouvrir un environnement (JSON)"),
            ("Ui.Demo", "Demo environment", "Environnement de démonstration"),
            ("Ui.Settings", "Settings", "Paramètres"),
            ("Ui.OpenAnnotations", "Edit the plugin annotations file", "Modifier le fichier d'annotations des plugins"),

            // Status
            ("Ui.ClickLoad", "Click \"Load data\" to read the environment. The System Administrator role is required.", "Cliquez sur « Charger les données » pour lire l'environnement. Le rôle Administrateur système est requis."),
            ("Ui.Loading", "Loading the environment…", "Chargement de l'environnement…"),
            ("Ui.LoadingColumns", "Loading the columns of {0}…", "Chargement des colonnes de {0}…"),
            ("Ui.Cancelled", "Loading cancelled.", "Chargement annulé."),
            ("Ui.OfflineSnapshot", "Offline: environment {0} saved on {1:yyyy-MM-dd HH:mm}.", "Hors ligne : environnement {0} enregistré le {1:yyyy-MM-dd HH:mm}."),
            ("Ui.MoreWarnings", "… and {0} more warnings (Journal tab).", "… et {0} autres avertissements (onglet Journal)."),
            ("Ui.Copied", "Summary copied to the clipboard.", "Résumé copié dans le presse-papier."),
            ("Ui.ExportDone", "Export done. Open the file?", "Export terminé. Ouvrir le fichier ?"),
            ("Ui.Exporting", "Exporting…", "Export en cours…"),
            ("Ui.AllTables", "(all tables)", "(toutes les tables)"),

            // Timeline
            ("Ui.TimelineEmpty", "Load the environment, then choose a table and a message.", "Chargez l'environnement, puis choisissez une table et un message."),
            ("Ui.EmptyLane", "Nothing runs at this stage.", "Rien ne s'exécute à cette étape."),
            ("Ui.PlatformOperation", "Platform operation", "Opération de la plateforme"),
            ("Ui.Transaction", "Database transaction", "Transaction de base de données"),
            ("Ui.TransactionTip", "Inside the database transaction: an exception here rolls back the whole operation.", "Dans la transaction de base de données : une exception ici annule toute l'opération."),
            ("Ui.PreValidationTip", "PreValidation runs outside the transaction for a top-level call (inside it when called from another plugin).", "PreValidation s'exécute hors transaction pour un appel de premier niveau (dedans s'il vient d'un autre plugin)."),
            ("Ui.BadgeOrder", "order?", "ordre ?"),
            ("Ui.BadgeImpersonation", "impersonation", "impersonation"),
            ("Ui.BadgeOutsideSolution", "outside solution", "hors solution"),

            // Details
            ("Ui.NoSelection", "Select an element of the timeline.", "Sélectionnez un élément de la frise."),
            ("Ui.General", "General", "Général"),
            ("Ui.Description", "Description", "Description"),
            ("Ui.Class", "Class", "Classe"),
            ("Ui.Source", "Source", "Source"),
            ("Ui.Deployment", "Deployment", "Déploiement"),
            ("Ui.Data", "Data", "Données"),
            ("Ui.WritesSource", "Writes known from", "Écritures connues par"),
            ("Ui.Reads", "Columns read", "Colonnes lues"),
            ("Ui.TriggerColumns", "Trigger columns", "Colonnes de déclenchement"),
            ("Ui.Event", "Event", "Événement"),
            ("Ui.Statistics", "Execution statistics", "Statistiques d'exécution"),
            ("Ui.Layers", "Layers", "Couches"),
            ("Ui.Details", "Details", "Détails"),
            ("Ui.Yes", "Yes", "Oui"),
            ("Ui.No", "No", "Non"),
            ("Ui.InvalidUser", "disabled or deleted user", "utilisateur désactivé ou supprimé"),
            ("Ui.OpenMaker", "Open in the maker portal", "Ouvrir dans le maker portal"),
            ("Ui.OpenPrt", "Open in Plugin Registration", "Ouvrir dans Plugin Registration"),
            ("Ui.PrtMissing", "The Plugin Registration tool is not installed in XrmToolBox.", "L'outil Plugin Registration n'est pas installé dans XrmToolBox."),
            ("Ui.DeclareWrites", "Declare the columns written…", "Déclarer les colonnes écrites…"),
            ("Ui.SearchAssembly", "Search text in the assembly…", "Rechercher du texte dans l'assembly…"),
            ("Ui.SearchAssemblyPrompt", "Text searched in the string literals of the assembly:", "Texte recherché dans les chaînes de l'assembly :"),
            ("Ui.NothingFound", "Nothing found.", "Aucun résultat."),
            ("Ui.CopySummary", "Copy a summary", "Copier un résumé"),
            ("Ui.CopyValue", "Copy", "Copier"),
            ("WritesSource.Unknown", "unknown", "inconnues"),
            ("WritesSource.Definition", "definition (XAML / flow)", "définition (XAML / flow)"),
            ("WritesSource.Annotation", "annotations file", "fichier d'annotations"),
            ("WritesSource.AssemblyScan", "assembly reading (heuristic)", "lecture de l'assembly (heuristique)"),

            // Alerts tab
            ("Ui.Ignore", "Ignore", "Ignorer"),
            ("Ui.Unignore", "Stop ignoring", "Ne plus ignorer"),
            ("Ui.ShowIgnored", "Show ignored", "Afficher les ignorées"),
            ("Ui.AlertCount", "{0} alerts · {1} ignored", "{0} alertes · {1} ignorées"),

            // Simulation tab
            ("Ui.SearchColumn", "Search a column", "Rechercher une colonne"),
            ("Ui.FollowTables", "Follow writes on other tables", "Suivre les écritures sur d'autres tables"),
            ("Ui.Simulate", "Simulate", "Simuler"),
            ("Ui.Clear", "Clear", "Effacer"),
            ("Ui.SampleValues", "Sample values (flow filters)", "Valeurs d'exemple (filtres des flows)"),
            ("Ui.SampleColumn", "Column", "Colonne"),
            ("Ui.SampleValue", "Value", "Valeur"),
            ("Ui.NoColumns", "Columns not available (offline environment without metadata).", "Colonnes indisponibles (environnement hors ligne sans métadonnées)."),
            ("Ui.TickColumns", "Tick at least one modified column.", "Cochez au moins une colonne modifiée."),

            // Observed mode
            ("Ui.ObservedMode", "Observed mode", "Mode observé"),
            ("Ui.LastHours", "Last hours:", "Dernières heures :"),
            ("Ui.CurrentTableOnly", "Current table and message only", "Table et message courants uniquement"),
            ("Ui.LoadTraceLog", "Read the Plugin Trace Log", "Lire le Plugin Trace Log"),
            ("Ui.LoadingTraceLog", "Reading the Plugin Trace Log…", "Lecture du Plugin Trace Log…"),
            ("Ui.TraceLogCount", "{0} operations", "{0} opérations"),
            ("Ui.TraceLogHint", "(the Plugin Trace Log must be enabled: Settings > Administration > System settings > Customization)", "(le Plugin Trace Log doit être activé : Paramètres > Administration > Paramètres système > Personnalisation)"),
            ("Ui.Executions", "executions", "exécutions"),
            ("Ui.MaxDepth", "depth", "profondeur"),
            ("Ui.Failure", "failure", "échec"),

            ("Ui.FormScripts", "Form JavaScript", "JavaScript de formulaire"),
            ("Ui.Journal", "Journal", "Journal"),

            // Settings
            ("Ui.SlowThreshold", "A04 – slow plugin threshold (ms)", "A04 – seuil plugin lent (ms)"),
            ("Ui.FailureThreshold", "A05 – failure rate threshold (%)", "A05 – seuil de taux d'échec (%)"),
            ("Ui.MinExecutions", "A05 – minimum executions", "A05 – exécutions minimales"),
            ("Ui.MaxWaves", "Simulation – maximum waves", "Simulation – vagues maximales"),
            ("Ui.IgnoredPrefixes", "Microsoft / ISV prefixes", "Préfixes Microsoft / éditeurs"),
            ("Ui.Rules", "Enabled rules", "Règles actives"),
            ("Ui.ScanAssemblies", "Read plugin assemblies to detect written columns (heuristic, slower)", "Lire les assemblies de plugins pour détecter les colonnes écrites (heuristique, plus lent)"),
            ("Ui.CheckLayers", "Check unmanaged layers (A13, one query per managed component)", "Vérifier les couches non managées (A13, une requête par composant managé)"),
            ("Ui.AnnotationsFile", "Plugin annotations file", "Fichier d'annotations des plugins"),
            ("Ui.Open", "Open", "Ouvrir"),
            ("Ui.Language", "Language", "Langue"),
            ("Ui.LanguageAuto", "XrmToolBox / Windows", "XrmToolBox / Windows"),
            ("Ui.ResetIgnored", "Reset ignored alerts", "Réinitialiser les alertes ignorées"),
            ("Ui.Cancel", "Cancel", "Annuler"),
            ("Ui.RestartForLanguage", "The new language applies when the tool is reopened.", "La nouvelle langue s'applique à la réouverture de l'outil."),
            ("Ui.RefreshForPrefixes", "Refresh (F5) to apply the new prefixes to every element.", "Rafraîchissez (F5) pour appliquer les nouveaux préfixes à tous les éléments."),

            // Annotations
            ("Ui.ColumnsWrittenOn", "Columns written on {0}:", "Colonnes écrites sur {0} :"),
            ("Ui.OtherTables", "Other tables (table: col1, col2; table2: col3)", "Autres tables (table : col1, col2 ; table2 : col3)"),
            ("Ui.CreatesTables", "Tables where records are created (comma separated)", "Tables où des lignes sont créées (séparées par des virgules)"),
            ("Ui.Notes", "Notes", "Notes"),

            // Multi export / comparison
            ("Ui.SelectedTables", "Selected tables", "Tables sélectionnées"),
            ("Ui.WholeSolution", "Whole solution", "Solution entière"),
            ("Ui.SelectAll", "Select all", "Tout sélectionner"),
            ("Ui.Format", "Format", "Format"),
            ("Ui.Folder", "Folder", "Dossier"),
            ("Ui.Target", "Target", "Cible"),
            ("Ui.UseCurrent", "Current environment", "Environnement courant"),
            ("Ui.Compare", "Compare", "Comparer"),
        };
    }
}
