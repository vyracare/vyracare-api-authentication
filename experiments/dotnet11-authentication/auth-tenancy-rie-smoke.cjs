const assert = require('node:assert/strict');
const crypto = require('node:crypto');
const base = new URL('http://127.0.0.1:51905');
const nonce = crypto.randomBytes(12).toString('hex');
const password = `Synthetic-${crypto.randomBytes(12).toString('hex')}`;
async function request(path, method, body, token) {
  const url = new URL(path, base);
  if (url.hostname !== '127.0.0.1' || url.port !== '51905' || !url.pathname.startsWith('/api/auth/')) throw Error('Only isolated loopback API');
  const response = await fetch(url, {method, headers:{'content-type':'application/json',...(token ? {authorization:`Bearer ${token}`} : {})},
    ...(body ? {body:JSON.stringify(body)} : {}), signal:AbortSignal.timeout(30000)});
  const text = await response.text();
  return {status:response.status, body:text ? JSON.parse(text) : null};
}
function claims(token) { assert.equal(typeof token, 'string'); return JSON.parse(Buffer.from(token.split('.')[1], 'base64url').toString()); }
async function create(label) {
  const email=`synthetic-${label}-${nonce}@example.invalid`;
  const payload={email,password,fullName:`Synthetic ${label}`,organization:{legalName:`Synthetic clinic ${label}`,tradeName:'Synthetic',document:null}};
  const registered=await request('/api/auth/register','POST',payload);
  assert.equal(registered.status,201,`registration ${label}: ${registered.status}`);
  assert.ok(registered.body.tenantId); assert.ok(registered.body.membershipId);
  const initial=claims(registered.body.token);
  assert.equal(initial.tenant_id,registered.body.tenantId); assert.equal(initial.tenant_role,'Owner');
  assert.equal((await request('/api/auth/register','POST',payload)).status,409);
  assert.equal((await request('/api/auth/login','POST',{email,password:'wrong-synthetic-password'})).status,401);
  const login=await request('/api/auth/login','POST',{email,password});
  assert.equal(login.status,200); assert.equal(claims(login.body.token).tenant_id,registered.body.tenantId);
  assert.equal(claims(login.body.token).tenant_role,'Owner');
  assert.ok(registered.body.id);
  return {tenant:registered.body.tenantId,token:login.body.token,email,id:registered.body.id};
}
(async()=>{
  const a=await create('a'), b=await create('b');
  assert.notEqual(a.tenant,b.tenant);
  for (const [own,other] of [[a,b],[b,a]]) {
    const employees=await request('/api/auth/employees/manage','GET',null,own.token);
    assert.equal(employees.status,200);
    const text=JSON.stringify(employees.body).toLowerCase();
    assert.ok(text.includes(own.email.toLowerCase()));
    assert.ok(!text.includes(other.email.toLowerCase()));
    assert.equal((await request(`/api/auth/employees/${own.id}`,'GET',null,own.token)).status,200);
    assert.equal((await request(`/api/auth/employees/${other.id}`,'GET',null,own.token)).status,404);
  }
  console.log('PASS synthetic auth and real tenancy emulators: owner registration, login and tenant isolation');
})().catch(error=>{console.error(error.message);process.exitCode=1;});
