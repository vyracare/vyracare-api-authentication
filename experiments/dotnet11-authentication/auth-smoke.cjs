const assert = require('node:assert/strict');
const crypto = require('node:crypto');
const base = new URL('http://127.0.0.1:51905');
const key='synthetic-signing-key-do-not-use-for-real';
function token(tenant, role) {
 const encode = value => Buffer.from(JSON.stringify(value)).toString('base64url');
 const v=encode({alg:'HS256',typ:'JWT'})+'.'+encode({sub:'synthetic-user',iss:'synthetic',aud:'synthetic',exp:Math.floor(Date.now()/1000)+300,tenant_id:tenant,membership_id:'synthetic-member',tenant_role:role});
 return v+'.'+crypto.createHmac('sha256',key).update(v).digest('base64url');
}
async function request(path, method, bearer, body) {
 const url=new URL(path,base); if(url.hostname!=='127.0.0.1'||url.port!=='51905') throw Error('Only isolated loopback');
 const response=await fetch(url,{method,headers:{'content-type':'application/json',...(bearer?{authorization:'Bearer '+bearer}:{})},...(body?{body:JSON.stringify(body)}:{}),signal:AbortSignal.timeout(5000)});
 return response.status;
}
(async()=>{
 const service='authentication';
 if(service==='authentication') {
  assert.equal(await request('/api/auth/employees/manage','GET',null),401);
  assert.equal(await request('/api/auth/employees/manage','GET',token('synthetic-a','Member')),403);
 } else {
  const path='/api/tenancy/tenants/synthetic-a/invitations', payload={email:'synthetic@example.invalid',role:'Member'};
  assert.equal(await request(path,'POST',null,payload),401);
  assert.equal(await request(path,'POST',token('synthetic-b','Owner'),payload),403);
  assert.equal(await request(path,'POST',token('synthetic-a','Member'),payload),403);
 }
 console.log('PASS synthetic HTTP authorization');
})().catch(error=>{console.error(error.message);process.exitCode=1});
