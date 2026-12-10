const assert = require('node:assert/strict');
const crypto = require('node:crypto');
const http = require('node:http');
const base = new URL('http://127.0.0.1:51905');
const run = crypto.randomBytes(12).toString('hex');
const tenant=`synthetic-tenant-${run}`, membership=`synthetic-membership-${run}`;
const email=`synthetic-${run}@example.invalid`, password=`Synthetic-${crypto.randomBytes(12).toString('hex')}`;
let provisions=0;
const mock=http.createServer((req,res)=>{
  if(req.method!=='POST'||req.url!=='/api/tenancy/internal/tenants'||req.headers['x-internal-api-key']!=='synthetic-internal-key') {res.writeHead(404);res.end();return;}
  let body='';req.on('data',chunk=>body+=chunk);req.on('end',()=>{
    try {
      const input=JSON.parse(body);
      assert.ok(input.userId); assert.match(input.idempotencyKey,/^owner-registration:/); assert.equal(input.legalName,'Clínica sintética');
      provisions++;
      const start=new Date(); const end=new Date(start.getTime()+30*86400000);
      res.writeHead(200,{'content-type':'application/json'});
      res.end(JSON.stringify({tenantId:tenant,membershipId:membership,role:'Owner',status:'Trialing',trialStartsAtUtc:start.toISOString(),trialEndsAtUtc:end.toISOString()}));
    } catch {res.writeHead(400);res.end();}
  });
});
async function request(path,body) {
 const url=new URL(path,base); if(url.hostname!=='127.0.0.1'||url.port!=='51905'||!url.pathname.startsWith('/api/auth/')) throw Error('Only synthetic loopback API');
 const response=await fetch(url,{method:'POST',headers:{'content-type':'application/json'},body:JSON.stringify(body),signal:AbortSignal.timeout(10000)});
 const text=await response.text(); return {status:response.status,body:text?JSON.parse(text):null};
}
function claims(token){assert.equal(typeof token,'string');const parts=token.split('.');assert.equal(parts.length,3);return JSON.parse(Buffer.from(parts[1],'base64url').toString());}
(async()=>{
 await new Promise(resolve=>mock.listen(51907,'127.0.0.1',resolve));
 try {
  const body={email,password,fullName:'Usuário sintético',organization:{legalName:'Clínica sintética',tradeName:'Teste',document:null}};
  const registered=await request('/api/auth/register',body);
  assert.equal(registered.status,201); assert.equal(registered.body.tenantId,tenant); assert.equal(registered.body.membershipId,membership); assert.equal(provisions,1);
  const initial=claims(registered.body.token); assert.equal(initial.tenant_id,tenant); assert.equal(initial.tenant_role,'Owner');
  const duplicate=await request('/api/auth/register',body); assert.equal(duplicate.status,409); assert.equal(provisions,1);
  const wrong=await request('/api/auth/login',{email,password:'synthetic-wrong-password'}); assert.equal(wrong.status,401);
  const login=await request('/api/auth/login',{email,password}); assert.equal(login.status,200);
  const actual=claims(login.body.token); assert.equal(actual.tenant_id,tenant); assert.equal(actual.tenant_role,'Owner');
  console.log('PASS synthetic registration, owner claims, duplicate and login');
 } finally {await new Promise(resolve=>mock.close(resolve));}
})().catch(error=>{console.error(error.message);process.exitCode=1});
