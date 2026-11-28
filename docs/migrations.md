# Migrations EF Core — du EnsureCreated temporaire à la vraie migration InitialCreate

**Pourquoi ce document.** Le code actuel crée le schéma via `Database.EnsureCreated()` quand
aucune migration n'existe (dépannage), et `Database.Migrate()` dès que des migrations sont présentes.
C'était un défaut **temporaire** : tant qu'`InitialCreate` n'existe pas, toute modification de schéma
sur une base existante est invisible (nouvelles tables/colonnes non créées).

## Étape 1 — Générer la migration (une seule fois, sur votre machine)

Prérequis : SDK .NET 10 + outils EF.

```powershell
# Visual Studio → Console du Gestionnaire de package
Install-Package Microsoft.EntityFrameworkCore.Tools
Add-Migration InitialCreate -Project src/Adhicom.Infrastructure -StartupProject src/Adhicom.Web -Context AdhicomDbContext -OutputDir Migrations

# ou en CLI
dotnet tool install --global dotnet-ef   # si absent
dotnet ef migrations add InitialCreate --project src/Adhicom.Infrastructure --startup-project src/Adhicom.Web --context AdhicomDbContext --output-dir Migrations
```

Vérifier le fichier généré (`AdhicomDbContextModelSnapshot` + `Migrations/<timestamp>_InitialCreate.cs`),
**commiter les deux** — la CI (`dotnet build`) les compilera.

## Étape 2 — Repartir d'une base saine (base de dev uniquement)

`EnsureCreated` et `Migrate` sont incompatibles sur une même base (les tables existent déjà sans
`__EFMigrationsHistory`). Comme le produit n'est pas en production :

```powershell
# DEV uniquement — détruit les données locales
dotnet ef database drop --project src/Adhicom.Infrastructure --startup-project src/Adhicom.Web --force
dotnet ef database update --project src/Adhicom.Infrastructure --startup-project src/Adhicom.Web
```

Le prochain démarrage (`dotnet run`) ré-exécute le seed (rôles, comptes démo, plans, contenu).

> Si une base doit être conservée sans destruction : marquer `InitialCreate` comme appliquée
> manuellement (`INSERT INTO "__EFMigrationsHistory"...`) est possible mais **non recommandé** —
> la dérive schéma/EnsureCreated est alors figée. Préférer la recréation en dev.

## Étape 3 — Vérifications

```powershell
dotnet ef migrations list --project src/Adhicom.Infrastructure --startup-project src/Adhicom.Web
dotnet ef migrations has-pending-model-changes --project src/Adhicom.Infrastructure --startup-project src/Adhicom.Web
```

`has-pending-model-changes` doit répondre « No changes ». L'ajouter à la CI après le premier `InitialCreate` (actuellement absent volontairement).

## Ce qui change côté application

- `Program.cs` : lancement → si des migrations existent → `MigrateAsync()` ; sinon repli `EnsureCreatedAsync()`. Rien à modifier.
- Tables récentes incluses dans le modèle : `Coupons`, `ProductReviews`, `StoreInvitations`, colonne `ProductImages.ThumbUrl`, `StoreSettings.AboutText/ReturnsText`, `Orders.CouponCode`, `Orders.DiscountTotal`.

## Règle d'or ensuite

Toute évolution du modèle = une nouvelle migration dédiée (`Add-Migration <Nom> -OutputDir Migrations`),
jamais d'édition manuelle du snapshot, et `dotnet ef migrations script --idempotent` relu avant le déploiement.
