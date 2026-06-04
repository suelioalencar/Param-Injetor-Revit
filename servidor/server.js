const express = require('express');
const fs = require('fs');
const path = require('path');
const crypto = require('crypto');
require('dotenv').config();

const app = express();
app.use(express.json({ limit: '1mb' }));

const PORT = process.env.PORT || 3000;
const WEBHOOK_SECRET = process.env.WEBHOOK_SECRET || '';
const RESET_SECRET = process.env.RESET_SECRET || '';

const DATA_PATH = path.join(__dirname, 'licenses.json');

function ensureDataFile() {
  if (!fs.existsSync(DATA_PATH)) {
    fs.writeFileSync(DATA_PATH, JSON.stringify({}, null, 2), 'utf8');
  }
}

function readDb() {
  ensureDataFile();
  const raw = fs.readFileSync(DATA_PATH, 'utf8').trim();
  if (!raw) return {};
  try {
    return JSON.parse(raw);
  } catch {
    return {};
  }
}

function writeDb(db) {
  fs.writeFileSync(DATA_PATH, JSON.stringify(db, null, 2), 'utf8');
}

function extractEmail(payload) {
  return (
    payload?.data?.buyer?.email ||
    payload?.customer?.email ||
    payload?.buyer?.email ||
    payload?.email ||
    null
  );
}

function generateLicenseKey(email) {
  const seed = `${email}|${Date.now()}|${Math.random()}`;
  const hash = crypto.createHash('sha256').update(seed).digest('hex').toUpperCase();
  const p1 = hash.substring(0, 4);
  const p2 = hash.substring(4, 8);
  const p3 = hash.substring(8, 12);
  return `COORD-${p1}-${p2}-${p3}`;
}

function nowIso() {
  return new Date().toISOString();
}

function oneYearFromNowIso() {
  const d = new Date();
  d.setFullYear(d.getFullYear() + 1);
  return d.toISOString();
}

function isExpired(expiresIso) {
  if (!expiresIso) return true;
  return new Date(expiresIso).getTime() < Date.now();
}

function findByEmail(db, email) {
  return Object.values(db).find(x => (x.email || '').toLowerCase() === (email || '').toLowerCase()) || null;
}

function findByKey(db, key) {
  if (!key) return null;
  return db[key] || null;
}

app.post('/webhook', (req, res) => {
  try {
    const incoming = req.header('x-webhook-secret') || '';
    if (!WEBHOOK_SECRET || incoming !== WEBHOOK_SECRET) {
      return res.status(401).json({ ok: false, message: 'Webhook não autorizado' });
    }

    const email = extractEmail(req.body);
    if (!email) {
      return res.status(400).json({ ok: false, message: 'E-mail não encontrado no payload' });
    }

    const db = readDb();
    const existing = findByEmail(db, email);
    if (existing) {
      return res.json({ ok: true, message: 'Licença já existente para este e-mail', key: existing.key });
    }

    const key = generateLicenseKey(email);
    db[key] = {
      key,
      email,
      hwid: null,
      expires: oneYearFromNowIso(),
      activated_at: null,
      created_at: nowIso()
    };

    writeDb(db);
    return res.json({ ok: true, key });
  } catch (err) {
    return res.status(500).json({ ok: false, message: err.message });
  }
});

app.post('/validate', (req, res) => {
  try {
    const { key, hwid } = req.body || {};
    if (!key || !hwid) {
      return res.status(400).json({ valid: false, message: 'Payload inválido: key e hwid são obrigatórios.' });
    }

    const db = readDb();
    const lic = findByKey(db, key);
    if (!lic) {
      return res.status(404).json({ valid: false, message: 'Chave não encontrada.' });
    }

    if (isExpired(lic.expires)) {
      return res.status(403).json({ valid: false, message: 'Licença expirada.' });
    }

    if (!lic.hwid) {
      lic.hwid = hwid;
      lic.activated_at = nowIso();
      db[key] = lic;
      writeDb(db);
      return res.json({ valid: true, message: 'Ativado com sucesso', expires: lic.expires });
    }

    if (lic.hwid !== hwid) {
      return res.status(403).json({ valid: false, message: 'Máquina não autorizada. Entre em contato com o suporte.' });
    }

    return res.json({ valid: true, expires: lic.expires, message: 'Licença válida' });
  } catch (err) {
    return res.status(500).json({ valid: false, message: err.message });
  }
});

app.post('/reset', (req, res) => {
  try {
    const { key, secret } = req.body || {};
    if (!key || !secret) {
      return res.status(400).json({ ok: false, message: 'Payload inválido: key e secret são obrigatórios.' });
    }

    if (!RESET_SECRET || secret !== RESET_SECRET) {
      return res.status(401).json({ ok: false, message: 'Secret inválido.' });
    }

    const db = readDb();
    const lic = findByKey(db, key);
    if (!lic) {
      return res.status(404).json({ ok: false, message: 'Chave não encontrada.' });
    }

    lic.hwid = null;
    lic.activated_at = null;
    db[key] = lic;
    writeDb(db);

    return res.json({ ok: true, message: 'HWID resetado com sucesso.' });
  } catch (err) {
    return res.status(500).json({ ok: false, message: err.message });
  }
});

app.get('/licenses', (req, res) => {
  try {
    const secret = req.query.secret || '';
    if (!RESET_SECRET || secret !== RESET_SECRET) {
      return res.status(401).json({ ok: false, message: 'Secret inválido.' });
    }

    const db = readDb();
    return res.json({ ok: true, licenses: Object.values(db) });
  } catch (err) {
    return res.status(500).json({ ok: false, message: err.message });
  }
});

app.get('/', (_req, res) => {
  res.json({ ok: true, service: 'coord-license-server', status: 'online' });
});

app.listen(PORT, () => {
  ensureDataFile();
  console.log(`License server running on port ${PORT}`);
});
