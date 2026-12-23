# Pipeline – account / Update
Environnement : contoso-demo · Généré le <date> par Event Pipeline Inspector 0.0.0.0

## Logique serveur déclarative (règles métier de portée Entité)
| Rang | Type | Nom | Filtrage | Run as | Images | Écritures | État |
|---|---|---|---|---|---|---|---|
| 0 | Règle métier | Credit limit required | creditlimit, customertypecode | Appelant |  | creditonhold | Actif |

## PreOperation (20) – dans la transaction
| Rang | Type | Nom | Filtrage | Run as | Images | Écritures | État |
|---|---|---|---|---|---|---|---|
| 1 | Plugin | Contoso.Plugins.Account.ValidateVat: Update of account ⚠ | vatnumber | Appelant |  |  | Actif |
| 1 | Workflow temps réel | Recalculate segment ⚠ | revenue | Propriétaire |  | customertypecode | Actif |
| 2 | Plugin | Contoso.Plugins.Account.CalculateCreditLimit: Update of account | revenue, numberofemployees | Appelant | PreImage(pre: revenue, creditlimit) | creditlimit | Actif |

## PostOperation (40) – dans la transaction
| Rang | Type | Nom | Filtrage | Run as | Images | Écritures | État |
|---|---|---|---|---|---|---|---|
| 1 | Plugin | Contoso.Plugins.Account.ShareWithTeam: Assign of account | toutes les colonnes (via Assign: ownerid) | Appelant |  | inconnu (code du plugin) | Actif |
| 1 | Plugin | Contoso.Plugins.Account.SyncToErp: Update of account | toutes les colonnes | Appelant |  | inconnu (code du plugin) | Actif |
| 5 | Plugin | Contoso.Plugins.Account.RollupToParent: Update of account | revenue | Appelant |  | revenue | Actif |
| 10 | Webhook | ERP webhook: Update of account | name, accountnumber | Appelant |  |  | Actif |
| 20 | Plugin | Contoso.Plugins.Account.LegacyScoring: Update of account | industrycode | Appelant |  | inconnu (code du plugin) | Désactivé |

## Asynchrone – exécuté après le commit, ordre non garanti
| Rang | Type | Nom | Filtrage | Run as | Images | Écritures | État |
|---|---|---|---|---|---|---|---|
| 1 | Plugin | Contoso.Plugins.Account.AuditTrail: Update of account | creditlimit, revenue | Appelant | PostImage(post: *) | +task | Actif |
| 1 | Workflow en arrière-plan | Notify the account manager | ownerid | Paul Durand |  |  | Actif |
| 1 | Cloud flow | Dataverse subscription 7f3c… (created by Julie Martin) | telephone1 | Propriétaire du flow |  |  | Actif |
| 1 | Cloud flow | Key account alert | revenue [revenue gt 1000000] | Propriétaire du flow |  | description | Actif |
| 1 | Cloud flow | Teams synchronization | toutes les colonnes | Propriétaire du flow |  | contact: description | Actif |

## Informatif (colonnes calculées, cumulatives, doublons, SLA, acheminement)
| Rang | Type | Nom | Filtrage | Run as | Images | Écritures | État |
|---|---|---|---|---|---|---|---|
|  | Colonne calculée | Margin (new_margin) | – |  |  | new_margin | Actif |

## Côté client (JavaScript de formulaire, règles métier de formulaire)
| Rang | Type | Nom | Filtrage | Run as | Images | Écritures | État |
|---|---|---|---|---|---|---|---|
|  | Script de formulaire | Contoso.Account.onRevenueChange | revenue | Appelant |  |  | Actif |

## Alertes
- **A01** (Critique) Contoso.Plugins.Account.RollupToParent: Update of account écrit revenue, qui fait partie de son propre déclencheur. → _Ajouter des filtering attributes, tester context.Depth, comparer avec la PreImage avant d'écrire._
- **A02** (Élevée) Contoso.Plugins.Account.SyncToErp: Update of account (PostOperation) s'exécute à chaque Update, quelles que soient les colonnes modifiées. → _Limiter aux colonnes réellement lues par le plugin._
- **A04** (Élevée) Contoso.Plugins.Account.CalculateCreditLimit: Update of account : moyenne 3400 ms (seuil 2000 ms). → _Passer en asynchrone ou alléger la logique ; le sandbox coupe à 2 minutes._
- **A05** (Élevée) Contoso.Plugins.Account.SyncToErp: Update of account : 10 % d'échecs (1500 / 15000). → _Consulter le Plugin Trace Log._
- **A08** (Élevée) ERP webhook: Update of account : appel synchrone vers Webhook https://erp.contoso.com/hooks/account dans la transaction. → _Passer en asynchrone pour sortir l'appel de la transaction._
- **A09** (Élevée) Notify the account manager s'exécute sous Paul Durand, utilisateur désactivé ou supprimé. → _Remplacer par un compte applicatif actif._
- **A03** (Moyenne) Rang en double en PreOperation (rang 1) : Contoso.Plugins.Account.ValidateVat: Update of account, Recalculate segment. → _Fixer des rangs distincts pour un ordre déterministe._
- **A06** (Moyenne) Contoso.Plugins.Account.AuditTrail: Update of account : step asynchrone sans suppression automatique des jobs réussis. → _Activer la suppression automatique pour limiter la table asyncoperation._
- **A07** (Moyenne) Contoso.Plugins.Account.AuditTrail: Update of account : PostImage « post » contient toutes les colonnes. → _Lister uniquement les colonnes utiles._
- **A10** (Moyenne) Teams synchronization : flow de portée Organisation sur Update sans colonnes de déclenchement ni filtre. → _Ajouter des colonnes de déclenchement ou une condition._
- **A14** (Info) Notify the account manager : workflow classique en arrière-plan. → _Envisager une migration vers Power Automate ou un plugin asynchrone._
- **A15** (Info) Contoso.Plugins.Account.LegacyScoring: Update of account est désactivé mais toujours présent dans : Contoso Core. → _Nettoyer ou documenter la raison._

## Simulation
Colonnes modifiées : name

49 éléments déclenchés dont 30 synchrones · temps synchrone estimé 17985 ms (7 sans statistiques)

### Vague 1 – account / Update (name)
| Résultat | Type | Nom | Raison |
|---|---|---|---|
| Se déclenche | Plugin | Contoso.Plugins.Account.SyncToErp: Update of account | Aucun filtrage : toutes les colonnes |
| Se déclenche | Webhook | ERP webhook: Update of account | Colonnes modifiées : name |
| Se déclenche | Cloud flow | Teams synchronization | Aucun filtrage : toutes les colonnes |
| Conditionnel | Colonne calculée | Margin (new_margin) | Calculée à la lecture : jamais stockée, aucun événement de pipeline. |
| Ne se déclenche pas | Règle métier | Credit limit required | Conditions sur d'autres colonnes |
| Ne se déclenche pas | Plugin | Contoso.Plugins.Account.ValidateVat: Update of account | Aucune colonne filtrée modifiée |
| Ne se déclenche pas | Workflow temps réel | Recalculate segment | Hors liste de déclenchement |
| Ne se déclenche pas | Plugin | Contoso.Plugins.Account.CalculateCreditLimit: Update of account | Aucune colonne filtrée modifiée |
| Ne se déclenche pas | Plugin | Contoso.Plugins.Account.ShareWithTeam: Assign of account | Step Assign : ne s'exécute que si ownerid est dans la Target |
| Ne se déclenche pas | Plugin | Contoso.Plugins.Account.RollupToParent: Update of account | Aucune colonne filtrée modifiée |
| Ne se déclenche pas | Plugin | Contoso.Plugins.Account.AuditTrail: Update of account | Aucune colonne filtrée modifiée |
| Ne se déclenche pas | Workflow en arrière-plan | Notify the account manager | Hors liste de déclenchement |
| Ne se déclenche pas | Cloud flow | Dataverse subscription 7f3c… (created by Julie Martin) | Message ou colonnes non concernés |
| Ne se déclenche pas | Cloud flow | Key account alert | Message ou colonnes non concernés |

### Vague 2 – account / Update (? Contoso.Plugins.Account.SyncToErp: Update of account, ERP webhook: Update of account) – conditionnel
| Résultat | Type | Nom | Raison |
|---|---|---|---|
| Conditionnel | Règle métier | Credit limit required | Peut être déclenché par les écritures inconnues de Contoso.Plugins.Account.SyncToErp: Update of account, ERP webhook: Update of account · peut ajouter creditonhold à la Target (condition) |
| Conditionnel | Plugin | Contoso.Plugins.Account.ValidateVat: Update of account | Peut être déclenché par les écritures inconnues de Contoso.Plugins.Account.SyncToErp: Update of account, ERP webhook: Update of account |
| Conditionnel | Workflow temps réel | Recalculate segment | Peut être déclenché par les écritures inconnues de Contoso.Plugins.Account.SyncToErp: Update of account, ERP webhook: Update of account · peut ajouter customertypecode à la Target (condition) |
| Conditionnel | Plugin | Contoso.Plugins.Account.CalculateCreditLimit: Update of account | Peut être déclenché par les écritures inconnues de Contoso.Plugins.Account.SyncToErp: Update of account, ERP webhook: Update of account · peut ajouter creditlimit à la Target (condition) |
| Conditionnel | Plugin | Contoso.Plugins.Account.SyncToErp: Update of account | Aucun filtrage : toutes les colonnes · l'Update n'a lieu que sous condition |
| Conditionnel | Plugin | Contoso.Plugins.Account.RollupToParent: Update of account | Peut être déclenché par les écritures inconnues de Contoso.Plugins.Account.SyncToErp: Update of account, ERP webhook: Update of account |
| Conditionnel | Webhook | ERP webhook: Update of account | Peut être déclenché par les écritures inconnues de Contoso.Plugins.Account.SyncToErp: Update of account, ERP webhook: Update of account |
| Conditionnel | Plugin | Contoso.Plugins.Account.AuditTrail: Update of account | Colonnes creditlimit écrite par Contoso.Plugins.Account.CalculateCreditLimit: Update of account |
| Conditionnel | Workflow en arrière-plan | Notify the account manager | Peut être déclenché par les écritures inconnues de Contoso.Plugins.Account.SyncToErp: Update of account, ERP webhook: Update of account |
| Conditionnel | Cloud flow | Dataverse subscription 7f3c… (created by Julie Martin) | Peut être déclenché par les écritures inconnues de Contoso.Plugins.Account.SyncToErp: Update of account, ERP webhook: Update of account |
| Conditionnel | Cloud flow | Key account alert | Dépend du filtre revenue gt 1000000 |
| Conditionnel | Cloud flow | Teams synchronization | Aucun filtrage : toutes les colonnes · l'Update n'a lieu que sous condition |
| Conditionnel | Colonne calculée | Margin (new_margin) | Calculée à la lecture : jamais stockée, aucun événement de pipeline. |
| Ne se déclenche pas | Plugin | Contoso.Plugins.Account.ShareWithTeam: Assign of account | Step Assign : ne s'exécute que si ownerid est dans la Target |

### Vague 2 – contact / Update (description)
| Résultat | Type | Nom | Raison |
|---|---|---|---|
| Se déclenche | Plugin | Contoso.Plugins.Contact.PropagateToAccount: Update of contact | Colonnes modifiées : description |
| Ne se déclenche pas | Plugin | Contoso.Plugins.Contact.NotifyNewOwner: Assign of contact | Step Assign : ne s'exécute que si ownerid est dans la Target |

### Vague 3 – account / Update (revenue; si description)
| Résultat | Type | Nom | Raison |
|---|---|---|---|
| Se déclenche | Workflow temps réel | Recalculate segment | Colonnes modifiées : revenue · peut ajouter customertypecode à la Target (condition) |
| Se déclenche | Plugin | Contoso.Plugins.Account.CalculateCreditLimit: Update of account | Colonnes modifiées : revenue · ajoute creditlimit à la Target |
| Se déclenche | Plugin | Contoso.Plugins.Account.SyncToErp: Update of account | Aucun filtrage : toutes les colonnes |
| Se déclenche | Plugin | Contoso.Plugins.Account.RollupToParent: Update of account | Colonnes modifiées : revenue |
| Se déclenche | Plugin | Contoso.Plugins.Account.AuditTrail: Update of account | Colonnes modifiées : creditlimit, revenue |
| Se déclenche | Cloud flow | Teams synchronization | Aucun filtrage : toutes les colonnes |
| Conditionnel | Cloud flow | Key account alert | Dépend du filtre revenue gt 1000000 |
| Conditionnel | Colonne calculée | Margin (new_margin) | Calculée à la lecture : jamais stockée, aucun événement de pipeline. |
| Ne se déclenche pas | Règle métier | Credit limit required | Conditions sur d'autres colonnes |
| Ne se déclenche pas | Plugin | Contoso.Plugins.Account.ValidateVat: Update of account | Aucune colonne filtrée modifiée |
| Ne se déclenche pas | Plugin | Contoso.Plugins.Account.ShareWithTeam: Assign of account | Step Assign : ne s'exécute que si ownerid est dans la Target |
| Ne se déclenche pas | Webhook | ERP webhook: Update of account | Aucune colonne filtrée modifiée |
| Ne se déclenche pas | Workflow en arrière-plan | Notify the account manager | Hors liste de déclenchement |
| Ne se déclenche pas | Cloud flow | Dataverse subscription 7f3c… (created by Julie Martin) | Message ou colonnes non concernés |

### Vague 3 – task / Create – conditionnel
| Résultat | Type | Nom | Raison |
|---|---|---|---|
| Conditionnel | Plugin | Contoso.Plugins.Task.AssignToQueue: Create of task | Le filtrage ne s'applique pas à ce message · cette vague n'a lieu que sous condition |

### Vague 3 – contact / Update (si description) – conditionnel
| Résultat | Type | Nom | Raison |
|---|---|---|---|
| Conditionnel | Plugin | Contoso.Plugins.Contact.PropagateToAccount: Update of contact | Colonnes description écrite par Teams synchronization |
| Ne se déclenche pas | Plugin | Contoso.Plugins.Contact.NotifyNewOwner: Assign of contact | Step Assign : ne s'exécute que si ownerid est dans la Target |

### Vague 4 – account / Update (revenue; si description; ? Contoso.Plugins.Account.SyncToErp: Update of account)
| Résultat | Type | Nom | Raison |
|---|---|---|---|
| Se déclenche | Workflow temps réel | Recalculate segment | Colonnes modifiées : revenue · peut ajouter customertypecode à la Target (condition) |
| Se déclenche | Plugin | Contoso.Plugins.Account.CalculateCreditLimit: Update of account | Colonnes modifiées : revenue · ajoute creditlimit à la Target |
| Se déclenche | Plugin | Contoso.Plugins.Account.SyncToErp: Update of account | Aucun filtrage : toutes les colonnes |
| Se déclenche | Plugin | Contoso.Plugins.Account.RollupToParent: Update of account | Colonnes modifiées : revenue |
| Se déclenche | Plugin | Contoso.Plugins.Account.AuditTrail: Update of account | Colonnes modifiées : creditlimit, revenue |
| Se déclenche | Cloud flow | Teams synchronization | Aucun filtrage : toutes les colonnes |
| Conditionnel | Règle métier | Credit limit required | Peut être déclenché par les écritures inconnues de Contoso.Plugins.Account.SyncToErp: Update of account · peut ajouter creditonhold à la Target (condition) |
| Conditionnel | Plugin | Contoso.Plugins.Account.ValidateVat: Update of account | Peut être déclenché par les écritures inconnues de Contoso.Plugins.Account.SyncToErp: Update of account |
| Conditionnel | Webhook | ERP webhook: Update of account | Peut être déclenché par les écritures inconnues de Contoso.Plugins.Account.SyncToErp: Update of account |
| Conditionnel | Workflow en arrière-plan | Notify the account manager | Peut être déclenché par les écritures inconnues de Contoso.Plugins.Account.SyncToErp: Update of account |
| Conditionnel | Cloud flow | Dataverse subscription 7f3c… (created by Julie Martin) | Peut être déclenché par les écritures inconnues de Contoso.Plugins.Account.SyncToErp: Update of account |
| Conditionnel | Cloud flow | Key account alert | Dépend du filtre revenue gt 1000000 |
| Conditionnel | Colonne calculée | Margin (new_margin) | Calculée à la lecture : jamais stockée, aucun événement de pipeline. |
| Ne se déclenche pas | Plugin | Contoso.Plugins.Account.ShareWithTeam: Assign of account | Step Assign : ne s'exécute que si ownerid est dans la Target |

### Vague 5 – account / Update (revenue; si description; ? Contoso.Plugins.Account.SyncToErp: Update of account)
| Résultat | Type | Nom | Raison |
|---|---|---|---|
| Se déclenche | Workflow temps réel | Recalculate segment | Colonnes modifiées : revenue · peut ajouter customertypecode à la Target (condition) |
| Se déclenche | Plugin | Contoso.Plugins.Account.CalculateCreditLimit: Update of account | Colonnes modifiées : revenue · ajoute creditlimit à la Target |
| Se déclenche | Plugin | Contoso.Plugins.Account.SyncToErp: Update of account | Aucun filtrage : toutes les colonnes |
| Se déclenche | Plugin | Contoso.Plugins.Account.RollupToParent: Update of account | Colonnes modifiées : revenue |
| Se déclenche | Plugin | Contoso.Plugins.Account.AuditTrail: Update of account | Colonnes modifiées : creditlimit, revenue |
| Se déclenche | Cloud flow | Teams synchronization | Aucun filtrage : toutes les colonnes |
| Conditionnel | Règle métier | Credit limit required | Peut être déclenché par les écritures inconnues de Contoso.Plugins.Account.SyncToErp: Update of account · peut ajouter creditonhold à la Target (condition) |
| Conditionnel | Plugin | Contoso.Plugins.Account.ValidateVat: Update of account | Peut être déclenché par les écritures inconnues de Contoso.Plugins.Account.SyncToErp: Update of account |
| Conditionnel | Webhook | ERP webhook: Update of account | Peut être déclenché par les écritures inconnues de Contoso.Plugins.Account.SyncToErp: Update of account |
| Conditionnel | Workflow en arrière-plan | Notify the account manager | Peut être déclenché par les écritures inconnues de Contoso.Plugins.Account.SyncToErp: Update of account |
| Conditionnel | Cloud flow | Dataverse subscription 7f3c… (created by Julie Martin) | Peut être déclenché par les écritures inconnues de Contoso.Plugins.Account.SyncToErp: Update of account |
| Conditionnel | Cloud flow | Key account alert | Dépend du filtre revenue gt 1000000 |
| Conditionnel | Colonne calculée | Margin (new_margin) | Calculée à la lecture : jamais stockée, aucun événement de pipeline. |
| Ne se déclenche pas | Plugin | Contoso.Plugins.Account.ShareWithTeam: Assign of account | Step Assign : ne s'exécute que si ownerid est dans la Target |

> Boucle : task / Create est redéclenché avec les mêmes colonnes ().
> Boucle : contact / Update est redéclenché avec les mêmes colonnes (description).
> Boucle : task / Create est redéclenché avec les mêmes colonnes ().
> Boucle : contact / Update est redéclenché avec les mêmes colonnes (description).
> Boucle : account / Update est redéclenché avec les mêmes colonnes (revenue, description).
> Boucle : task / Create est redéclenché avec les mêmes colonnes ().
> Boucle : contact / Update est redéclenché avec les mêmes colonnes (description).
> Hypothèse pessimiste : les écritures de ces éléments sont inconnues et peuvent déclencher des éléments filtrés (affichés conditionnels). Déclarez-les dans le fichier d'annotations pour lever le doute : Contoso.Plugins.Account.SyncToErp: Update of account
> Les systèmes externes appelés par webhook / service endpoint peuvent réécrire dans Dataverse (nouvelle opération, hors de cette chaîne) ; déclarez leurs écritures dans le fichier d'annotations : ERP webhook: Update of account

```mermaid
sequenceDiagram
    autonumber
    participant C as Caller
    participant P as Dataverse
    participant A as Async service
    C->>P: Update account
    Note over P: Logique serveur déclarative (règles métier de portée Entité)
    P->>P: 0 Règle métier – Credit limit required
    rect rgba(100, 150, 255, 0.1)
    Note over P: Transaction
    Note over P: PreOperation (20) – dans la transaction
    P->>P: 1 Plugin – Contoso.Plugins.Account.ValidateVat: Update of account
    P->>P: 1 Workflow temps réel – Recalculate segment
    P->>P: 2 Plugin – Contoso.Plugins.Account.CalculateCreditLimit: Update of account
    Note over P: Platform operation
    Note over P: PostOperation (40) – dans la transaction
    P->>P: 1 Plugin – Contoso.Plugins.Account.ShareWithTeam: Assign of account
    P->>P: 1 Plugin – Contoso.Plugins.Account.SyncToErp: Update of account
    P->>P: 5 Plugin – Contoso.Plugins.Account.RollupToParent: Update of account
    P->>P: 10 Webhook – ERP webhook: Update of account
    end
    P-->>C: Commit
    Note over P: Asynchrone – exécuté après le commit, ordre non garanti
    P->>A: 1 Plugin – Contoso.Plugins.Account.AuditTrail: Update of account
    P->>A: 1 Workflow en arrière-plan – Notify the account manager
    P->>A: 1 Cloud flow – Dataverse subscription 7f3c… (created by Julie Martin)
    P->>A: 1 Cloud flow – Key account alert
    P->>A: 1 Cloud flow – Teams synchronization
```
