# SL Tools — License Server

Node.js/Express licensing server for the **SL Tools** Revit plugin.  
Deployed on [Railway](https://railway.app).

---

## Endpoints

| Method | Route | Description |
|--------|-------|-------------|
| `POST` | `/webhook` | Called by Hotmart/Kiwify after purchase — creates a license key |
| `POST` | `/validate` | Called by the plugin on startup — validates key + HWID |
| `POST` | `/reset` | Admin: resets HWID so a key can activate on a new machine |
| `GET`  | `/licenses?secret=` | Admin: lists all licenses |
| `GET`  | `/` | Health check |

---

## Setup

### 1. Clone this repo
```bash
git clone https://github.com/<your-user>/sl-tools-license-server.git
cd sl-tools-license-server
npm install
```

### 2. Configure environment
```bash
cp .env.example .env
# Edit .env and fill in WEBHOOK_SECRET and RESET_SECRET
```

### 3. Run locally
```bash
npm start
```

---

## Railway Deploy

1. Push this repo to GitHub (only this folder — **not** the C# plugin project).
2. Go to [railway.app](https://railway.app) → **New Project** → **Deploy from GitHub repo**.
3. Select this repository.
4. In **Variables**, add:
   - `WEBHOOK_SECRET` — the secret you configure in Hotmart/Kiwify
   - `RESET_SECRET` — your private admin secret
5. Railway detects `package.json` and deploys automatically.

> ⚠️ `licenses.json` and `.env` are in `.gitignore` — **never commit them**.  
> Railway persists `licenses.json` on disk between deploys as long as you use a Railway Volume.

---

## Webhook payload (Hotmart / Kiwify)

The server reads the buyer e-mail from these fields (tries each in order):
- `data.buyer.email` (Hotmart)
- `customer.email` (Kiwify)
- `buyer.email`
- `email`

Set the webhook URL in Hotmart/Kiwify to:
```
https://<your-railway-domain>/webhook
```
And add the header `x-webhook-secret: <WEBHOOK_SECRET>`.
