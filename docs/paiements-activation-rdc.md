# Activation des passerelles de paiement (RDC) — procédure opérateur

> **Statut réel : AUCUNE passerelle n'est activée par défaut.** COD + paiement manuel sont opérationnels
> sans aucun compte externe. Ce document décrit la mise en service des passerelles préparées
> (`Moko Afrika`, `OPTGateway`, `Nomba`, `Malipo`) et des alternatives locales sérieuses identifiées.
> Aucun de ces comptes ne peut être créé sans votre entreprise — les étapes marquées ⚠️ demandent des pièces.

## Principes non négociables (rappel)

1. **Les fonds n'entrent JAMAIS sur les comptes Adhicom.** Chaque commerçant reçoit un compte sous-marchand
   (KYC) directement chez le prestataire ; Adhicom ne fait que déclencher des sessions de paiement et recevoir des webhooks.
2. Les secrets passent **uniquement par variables d'environnement** (`MOKO_SECRET`, `OPTGATEWAY_SECRET`, `NOMBA_SECRET`, `MALIPO_SECRET`) — jamais en base, jamais dans Git.
3. Le webhook `POST /webhooks/payments/{provider}` vérifie **HMAC-SHA256**, compare en temps constant,
   re-lit le montant en base avant de marquer payé, et est idempotent (`PaymentWebhookEvents`).
4. Activation progressive : 2–3 boutiques pilotes → observation 2–4 semaines → généralisation.

## Pièces généralement exigées (agrégateurs RDC)

- Statuts + **RCCM** (Registre du commerce) et **Identification nationale** de la société ;
- Attestation de régularité fiscale / NIF, attestation bancaire de domiciliation ;
- ID dirigeant + téléphone/e-mail professionnel ;
- RIB bancaire ou numéro Mobile Money du marchand (compte de règlement) ;
- Volumes mensuels estimés (pour les conditions de frais).
- Le dossier peut prendre **plusieurs semaines** ; planifier avant le lancement commercial.

## Options identifiées en RDC (vérifier les conditions au moment de la signature)

### 1. Moko Afrika — `mokoafrika.com` (candidat principal RDC)
- Agrégateur Mobile Money + cartes + POS, API développeur, interopérabilité M-Pesa / Orange Money / Airtel Money (communiqués B2B 2026).
- Contact : via le site officiel / LinkedIn Moko Afrika (demande B2B). **Pas de self-service public documenté** — compte marchand via équipe commerciale.
- À demander : URL de base sandbox/production, format HMAC du webhook (en-tête vs corps), politique de signature à la rotation, délais de règlement, frais MDR (Merchant Discount Rate).
- ENV : `MOKO_SECRET=<secret webhook>` (+ `Moko:BaseUrl`, `Moko:MerchantId` à ajouter si fournis).

### 2. OPTGateway (Enywork SARL, Kinshasa) — `optsolution.pro` (candidat local agile)
- Passerelle d'**Enywork SARL** (Kinshasa, depuis 2017) — M-Pesa, Orange Money, Airtel Money, Afrimoney,
  illicocash, Visa/Mastercard ; CDF et USD ; liens de paiement, page sécurisée ou API ; tableaux de bord.
- Contact public : `support@enywork.com` · +243 978 616 690 · optsolution.pro.
- SDK PHP et Node.js annoncés — une adaptation .NET (client HTTP fin) reste nécessaire ; notre implémentation
  générique `HostedCheckoutProvider` couvre l'init + webhook HMAC dès que l'URL de base et le contrat webhook sont connus.
- À demander : endpoints production/sandbox, exemples de payloads (init + webhook signé), IP de sortie pour la whitelist, frais CDF vs USD.
- ENV : `OPTGATEWAY_SECRET=<secret webhook>`.

### 3. Nomba — `developer.nomba.com` (Nigeria ; à cadrer pour la RDC)
- CBN-licensed ; API checkout/cartes/USSD/QR/transferts. Forte présence Nigeria ; décaissement vers RDC documenté (Global Payout, 2026).
- **À clarifier avant signature** : encaissement marchand depuis la RDC (non documenté publiquement),
  règlement en USD/CDF, sous-marchands. Utile si vous opérez aussi au Nigeria ou pour des cartes internationales.
- Doc : https://developer.nomba.com · OAuth2. ENV : `NOMBA_SECRET=<secret>`.

### 4. Malipo — statut à confirmer ⚠️
- **Informations publiques vérifiables insuffisantes au moment de la rédaction.** Avant tout engagement :
  contacter le fournisseur, obtenir le contrat, la grille de frais MDR, l'URL sandbox et le format de signature webhook.
- ENV : `MALIPO_SECRET=<secret>`. L'adaptateur générique en place fonctionne dès que ces éléments sont connus.

### Alternatives sérieuses identifiées (à évaluer)
- **Alma RDC** — `almardc.cd` — agrégation M-Pesa/Orange Money/Airtel Money/Afrimoney, grille publique (03/2026) : 3,5 % encaissement MM,
  2,5 % décaissement, 0,3 % virements, sans abonnement ; société immatriculée RCCM CD/KNG/RCCM/22-B-02416, agréée BCC.
- **FlexPay / Maxicash / Maishapay** — agrégateurs cités par les développeurs RDC ; modèles similaires, à comparer frais/SLA.

## Procédure type d'activation (par boutique pilote)

1. Contrat PSP signé par le commerçant (KYC marchand côté PSP — Adhil & Co n'est jamais contrepartie).
2. Adhil & Co reçoit : `BaseUrl`, `MerchantId`, `WebhookSecret` de **test**.
3. Configurer `.env` → `<PROVIDER>_SECRET=...` (+ `Provider:BaseUrl` si ajouté au déploiement), redémarrer.
4. Boutique test → activer la passerelle dans `/app/settings/payments` (instructions publiques : numéro marchand/identifiant).
5. Tester : init de paiement → webhook → commande marquée `Paid` ; vérifier `PaymentWebhookEvents` (idempotence).
6. Rotation du secret : modifier `.env` → redéploiement ; l'ancienne signature devient invalide immédiatement.
7. Passage production : secret production + pilote limité → suivi 14 jours → généralisation.

## Check-list conformité avant go-live passerelle

- [ ] Contrat marchand signé (KYC complet côté PSP pour chaque boutique activée)
- [ ] Secret webhook en variable d'environnement (jamais en base/dépôt)
- [ ] `PaymentWebhookEvents` purge/rotation définie (conservation 12 mois conseillée)
- [ ] Remboursement : procédure documentée (espèces côté COD ; PSP pour les passerelles)
- [ ] Réconciliation hebdomadaire PSP vs commandes `Paid` (export `/app/analytics/export` + rapport PSP)
