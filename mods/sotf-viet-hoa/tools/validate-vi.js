// Validates SotfVietHoa Assets/vi.json against an offline EN dump (which stays outside git).
// Usage: node mods/sotf-viet-hoa/tools/validate-vi.js <en_paired.json> [vi.json]
const fs = require('fs');
const path = require('path');

const enPath = process.argv[2];
const viPath = process.argv[3] || path.join(__dirname, '..', 'SotfVietHoa', 'Assets', 'vi.json');

if (!enPath || !fs.existsSync(enPath)) {
  console.error('Usage: node validate-vi.js <en_paired.json> [vi.json]');
  process.exit(2);
}

const en = JSON.parse(fs.readFileSync(enPath, 'utf8'));
const vi = JSON.parse(fs.readFileSync(viPath, 'utf8'));

function extractTokens(str) {
  const braces = (str.match(/\{[^}]+\}/g) || []).sort();
  const tags = (str.match(/<\/?[a-zA-Z][^>]*>/g) || []).sort();
  const printf = (str.match(/%[sdif]/g) || []).sort();
  return { braces, tags, printf };
}

let totalEn = 0, totalVi = 0, missing = 0, empty = 0, tokenErrors = 0;
const samples = [];

for (const [table, enRows] of Object.entries(en)) {
  const keys = Object.keys(enRows);
  if (keys.length === 0) continue;
  const viRows = vi[table] || {};
  for (const key of keys) {
    totalEn++;
    const enVal = enRows[key];
    if (!(key in viRows)) {
      missing++;
      if (samples.length < 20) samples.push(`MISSING ${table}.${key}`);
      continue;
    }
    const viVal = viRows[key];
    totalVi++;
    if (enVal.trim() !== '' && (!viVal || viVal.trim() === '')) {
      empty++;
      if (samples.length < 20) samples.push(`EMPTY ${table}.${key}`);
      continue;
    }
    const a = extractTokens(enVal);
    const b = extractTokens(viVal);
    if (JSON.stringify(a) !== JSON.stringify(b)) {
      tokenErrors++;
      if (samples.length < 20) {
        samples.push(`TOKEN_MISMATCH ${table}.${key}\n  EN: ${enVal}\n  VI: ${viVal}\n  EN_TOK: ${JSON.stringify(a)}\n  VI_TOK: ${JSON.stringify(b)}`);
      }
    }
  }
}

console.log(`Checked: ${totalVi}/${totalEn} keys | missing=${missing} | empty=${empty} | tokenErrors=${tokenErrors}`);
if (samples.length > 0) console.log(samples.join('\n'));
process.exit(missing === 0 && empty === 0 && tokenErrors === 0 ? 0 : 1);
