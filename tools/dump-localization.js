// Reads the text out of one of the game's localization bundles (read only).
// node tools/dump-localization.js <bundle> <out.json>
// Bundles: <game>/SonsOfTheForest_Data/StreamingAssets/**/localization-string-tables-*.bundle (texts), localization-assets-shared*.bundle (keys)
// Raw string scan: good for counting and reading. It does NOT pair keys with texts; do that in game through LocalizationTools.
// The output is the game's own text: never publish it.
const fs=require('fs');
function lz4(s,n){const d=Buffer.alloc(n);let i=0,o=0;while(i<s.length){const t=s[i++];let l=t>>4;if(l==15){let b;do{b=s[i++];l+=b}while(b==255)}s.copy(d,o,i,i+l);i+=l;o+=l;if(i>=s.length)break;const f=s[i]|s[i+1]<<8;i+=2;let m=t&15;if(m==15){let b;do{b=s[i++];m+=b}while(b==255)}m+=4;while(m--)d[o]=d[o++-f]}return d}
const b=fs.readFileSync(process.argv[2]);let p=0;const z=()=>{let e=b.indexOf(0,p);const s=b.toString('latin1',p,e);p=e+1;return s};
const sig=z();const ver=b.readUInt32BE(p);p+=4;const v1=z(),v2=z();p+=8;const cs=b.readUInt32BE(p),us=b.readUInt32BE(p+4),fl=b.readUInt32BE(p+8);p+=12;if(ver>=7)p=(p+15)&~15;
const at=(fl&0x80)?b.length-cs:p;const raw=b.subarray(at,at+cs);const c=fl&63;if(c==1)throw 'lzma info';const inf=c?lz4(raw,us):raw;if(!(fl&0x80))p+=cs;if(fl&0x200)p=(p+15)&~15;
let q=16;const n=inf.readUInt32BE(q);q+=4;const out=[];for(let i=0;i<n;i++){const u=inf.readUInt32BE(q),k=inf.readUInt32BE(q+4),g=inf.readUInt16BE(q+8);q+=10;const s=b.subarray(p,p+k);p+=k;const m=g&63;out.push(m==0?s:m==1?(()=>{throw 'lzma'})():lz4(s,u))}
const d=Buffer.concat(out);console.error(sig,ver,v2,'flags',fl.toString(16),'blocks',n,'size',d.length);
const r=[];for(let i=0;i+4<d.length;i+=4){const l=d.readUInt32LE(i);if(l>0&&l<6000&&i+4+l<=d.length){const s=d.toString('utf8',i+4,i+4+l);if(!/[\x00-\x08\x0e-\x1f\ufffd]/.test(s)){r.push(s);i+=((l+3)&~3)}}}
fs.writeFileSync(process.argv[3],JSON.stringify(r,null,1));console.log(r.length,'strings',r.join(' ').length,'chars');console.log(r.slice(0,30),r.slice(-15))
