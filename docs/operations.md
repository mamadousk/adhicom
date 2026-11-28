# Opérations & supervision Adhicom

Contenu : monitoring, Sentry, rclone hors-site, page de statut hébergée, gestion des incidents.
Sauvegarde/restauration : `docs/sauvegarde-restauration.md`. Sécurité générale : `docs/securite.md`.

## 1. Monitoring de base (VPS / Docker)

- **Santé applicative** : `GET /health` (health checks ASP.NET) — brancher UptimeRobot/Better Stack/Pingdom dessus, intervalle 1–5 min, alerte e-mail + SMS.
- **Santé base** : `pg_isready -h 127.0.0.1 -U adhicom` ; en compose, surveiller le service `db` (restart policy).
- **Logs** : l'application écrit sur stdout (Docker) ; activer `json-file`/`local` logging driver avec rotation (`max-size: 10m`, `max-file: 5`) ou expédier vers Loki/Grafana.
- **Disque** : alerter à 80 % (les dumps + uploads peuvent saturer un petit VPS).
- **Certificats** : alerter à J-14 si TLS géré par certbot/Nginx (`certbot renew --dry-run` mensuel).
- **ForwardedHeaders** : en prod derrière Nginx, `UseForwardedHeaders` est actif ; sécuriser la confiance d'hôtes (`ForwardedHeadersOptions.KnownProxies/KnownNetworks`) si le réseau n'est pas entièrement maîtrisé.

## 2. Sentry (erreurs applicatives) — env-gated

Code préparé : `Program.cs` appelle `UseSentry(...)` **uniquement si** `Sentry:Dsn` ou `SENTRY_DSN` est défini ; sinon le SDK se désactive silencieusement. `SendDefaultPii = false` (aucune donnée personnelle), `TracesSampleRate = 0.1`.

Création :
1. compte sur sentry.io (plan gratuit suffisant pour démarrer) → organisation → projet **ASP.NET Core** ;
2. copier le DSN → variable d'environnement `SENTRY_DSN=https://<clé>@<hôte>/<projet>` ;
3. redéployer ; déclencher une erreur de test en staging ; vérifier l'événement dans sentry.io ;
4. alertes : issue créée → Slack/e-mail ; budget d'erreur (ex. alerte si >20 events/h).

Si vous préférez le SDK officiel épinglé : `Sentry.AspNetCore` est déjà référencé (4.11.0 — ajuster si la restauration l'exige). **Ne jamais commiter le DSN.**

## 3. Sauvegarde hors-site avec rclone (chiffrée)

`deployment/backup.sh` envoie automatiquement le dump et les uploads si `RCLONE_REMOTE` est défini (sinon : sauvegarde locale uniquement + avertissement).

```bash
# Installation + configuration (interactif)
sudo apt install -y rclone        # ou curl https://rclone.org/install.sh | sudo bash
rclone config create adhicom-backup s3 \
  provider=Backblaze \
  access_key_id=XXX secret_access_key=YYY \
  endpoint=s3.eu-central-003.backblazeb2.com \
  --non-interactive
# Chiffrage au repos (optionnel mais conseillé)
rclone config create adhicom-backup-crypt crypt remote=adhicom-backup:adhicom \
  password=VOTRE_MOT_DE_PASSE_LONG password2=VOTRE_SALT

# .env
RCLONE_REMOTE=adhicom-backup-crypt:path
RCLONE_CONFIG=/root/.config/rclone/rclone.conf
```

- Rétention distante appliquée par le script : suppression automatique des objets > 60 jours.
- **Tester la restauration hors-site chaque mois** : `rclone copy adhicom-backup-crypt:path /tmp/restore-test --include "*.dump"` puis `deployment/restore-test.sh`.
- Fournisseurs compatibles : Backblaze B2, S3, Scaleway, OVH Object Storage, Synology/FTP personnel.

## 4. Page de statut hébergée (status.adhicom.com)

`/statut` (incluse dans l'app) montre un état léger vu depuis l'instance — utile mais **pas autoritaire** (une instance morte ne peut pas dire qu'elle est morte). Pour une vraie page de statut publique :

1. Service externe : **Instatus**, **Atlassian Statuspage**, **Better Stack Status** (gratuits en départ) ou page statique sur un hôte indépendant (ex. GitHub Pages/Netlify/Cloudflare Pages — domaine `status.adhicom.com`) ;
2. Moniteurs liés : `/health` de l'app, page `adhicom.com`, latence, et (optionnel) base via endpoint interne restreint ;
3. Incidents : publier un événement + post-mortem sous 72 h ; s'abonner aux mises à jour pour les clients Business ;
4. Lien footer : `/statut` → redirige ou mentionne la page externe quand configurée.

## 5. Gestion des incidents (résumé)

| Étape | Action |
|---|---|
| Détection | Alerte monitoring/Sentry/support |
| Qualification | Sévérité (S1 global · S2 multi-boutiques · S3 mineur) + périmètre |
| Mitigation | Rollback (`docker compose up -d --build` de la version N-1), désactivation feature flags, mode lecture |
| Communication | `/statut` + mail clients Business si S1/S2 > 30 min |
| Post-mortem | Sous 72 h : cause racine, chronologie, actions correctives (blameless) |

## 6. Points d'attention production

- Secrets : uniquement `.env`/vault (`POSTGRES_PASSWORD`, `SMTP_PASSWORD`, `*_SECRET`, `SENTRY_DSN`, `ADMIN_PASSWORD`).
- `ASPNETCORE_ENVIRONMENT=Production` ; `/health` et `/erreur` joignables ; HSTS actif.
- Uploads persistent via volume Docker (`uploads/`) — sauvegardés par `backup.sh`.
- Rate limiting actif (`public-forms` 10 req/min/IP) ; derrière Nginx, `limit_req_zone` recommandé en plus.
- Certificat TLS : Nginx + certbot (HTTP-01) ou Cloudflare Full (Strict) si proxifié — la résolution des domaines personnalisés repose sur le DNS (voir `/app/domains`).
