const assert = require('node:assert/strict');
const crypto = require('node:crypto');
const http = require('node:http');
const auth = new URL('http://127.0.0.1:51905');
const tenancy = new URL('http://127.0.0.1:51906');
const run = crypto.randomBytes(12).toString('hex');
const password = `Synthetic-${crypto.randomBytes(12).toString('hex')}`;
async function request(base,path,method,body,headers={}) {
  const url=new URL(path,base);
  if(url.hostname!=='127.0.0.1'||!['51905','51906'].includes(url.port)) throw Error('Only isolated loopback services are allowed');
  const response=await fetch(url,{method,headers:{'content-type':'application/json',...headers},...(body?{body:JSON.stringify(body)}:{}),signal:AbortSignal.timeout(12000)});
  const text=await response.text();return {status:response.status,body:text?JSON.parse(text):null};
}
function claims(token) {assert.equal(typeof token,'string');const parts=token.split('.');assert.equal(parts.length,3);return JSON.parse(Buffer.from(parts[1],'base64url').toString());}
(async()=>{
 const accounts=[0,1].map(i=>({email:`synthetic-${i}-${run}@example.invalid`,password,fullName:`Pessoa sintÃƒÆ’Ã†â€™Ãƒâ€šÃ‚Â©tica ${i}`,organization:{legalName:`ClÃƒÆ’Ã†â€™Ãƒâ€šÃ‚Â­nica sintÃƒÆ’Ã†â€™Ãƒâ€šÃ‚Â©tica ${i}`,tradeName:`Teste ${i}`,document:null}}));
 const created=[];
 for(const account of accounts) {
  const result=await request(auth,'/api/auth/register','POST',account);
  assert.equal(result.status,201);
  assert.ok(result.body.id && result.body.tenantId && result.body.membershipId);
  const payload=claims(result.body.token);
  assert.equal(payload.tenant_id,result.body.tenantId);assert.equal(payload.tenant_role,'Owner');assert.equal(payload.access_level,'Administrador');
  const listed=await request(tenancy,`/api/tenancy/internal/users/${result.body.id}/memberships`,'GET',null,{'x-internal-api-key':'synthetic-internal-key'});
  assert.equal(listed.status,200);assert.equal(listed.body.length,1);assert.equal(listed.body[0].tenantId,result.body.tenantId);
  assert.equal(Date.parse(listed.body[0].trialEndsAtUtc)-Date.parse(listed.body[0].trialStartsAtUtc),30*86400000);
  created.push(result.body);
 }
 assert.notEqual(created[0].tenantId,created[1].tenantId);
 const duplicate=await request(auth,'/api/auth/register','POST',accounts[0]);assert.equal(duplicate.status,409);
 const invalid=await request(auth,'/api/auth/login','POST',{email:accounts[0].email,password:'synthetic-wrong-password'});assert.equal(invalid.status,401);
 const login=await request(auth,'/api/auth/login','POST',{email:accounts[0].email,password});assert.equal(login.status,200);
 assert.equal(claims(login.body.token).tenant_id,created[0].tenantId);
 const wrongTenant=await request(tenancy,`/api/tenancy/tenants/${created[1].tenantId}/invitations`,'POST',{email:`invite-${run}@example.invalid`,role:'Member'},{authorization:`Bearer ${login.body.token}`});
 assert.equal(wrongTenant.status,403);
 const invitation=await request(tenancy,`/api/tenancy/tenants/${created[0].tenantId}/invitations`,'POST',{email:accounts[1].email,role:'Member'},{authorization:`Bearer ${created[0].token}`});
 assert.equal(invitation.status,200); assert.equal(typeof invitation.body.token,'string');
 const wrongUser=await request(tenancy,'/api/tenancy/invitations/accept','POST',{token:invitation.body.token},{authorization:`Bearer ${created[0].token}`});
 assert.equal(wrongUser.status,403);
 const accepted=await request(tenancy,'/api/tenancy/invitations/accept','POST',{token:invitation.body.token},{authorization:`Bearer ${created[1].token}`});
 assert.equal(accepted.status,200); assert.equal(accepted.body.tenantId,created[0].tenantId); assert.equal(accepted.body.role,'Member');
 const replay=await request(tenancy,'/api/tenancy/invitations/accept','POST',{token:invitation.body.token},{authorization:`Bearer ${created[1].token}`});
 assert.equal(replay.status,200); assert.equal(replay.body.membershipId,accepted.body.membershipId);
 const replayWrongUser=await request(tenancy,'/api/tenancy/invitations/accept','POST',{token:invitation.body.token},{authorization:`Bearer ${created[0].token}`});
 assert.equal(replayWrongUser.status,403);
 const existingInvite=await request(tenancy,`/api/tenancy/tenants/${created[0].tenantId}/invitations`,'POST',{email:accounts[1].email,role:'Administrator'},{authorization:`Bearer ${created[0].token}`});
 assert.equal(existingInvite.status,200);
 const existingAccepted=await request(tenancy,'/api/tenancy/invitations/accept','POST',{token:existingInvite.body.token},{authorization:`Bearer ${created[1].token}`});
 assert.equal(existingAccepted.status,200); assert.equal(existingAccepted.body.membershipId,accepted.body.membershipId); assert.equal(existingAccepted.body.role,'Member');
 const existingReplay=await request(tenancy,'/api/tenancy/invitations/accept','POST',{token:existingInvite.body.token},{authorization:`Bearer ${created[1].token}`});
 assert.equal(existingReplay.status,200); assert.equal(existingReplay.body.membershipId,accepted.body.membershipId); assert.equal(existingReplay.body.role,'Member');
 const memberships=await request(tenancy,`/api/tenancy/internal/users/${created[1].id}/memberships`,'GET',null,{'x-internal-api-key':'synthetic-internal-key'});
 assert.equal(memberships.status,200); assert.equal(memberships.body.length,2);
 assert.deepEqual(new Set(memberships.body.map(item=>item.tenantId)),new Set([created[0].tenantId,created[1].tenantId]));
 assert.equal(memberships.body.find(item=>item.tenantId===created[0].tenantId).role,'Member');
 const concurrentInvite=await request(tenancy,`/api/tenancy/tenants/${created[1].tenantId}/invitations`,'POST',{email:accounts[0].email,role:'Member'},{authorization:`Bearer ${created[1].token}`});
 assert.equal(concurrentInvite.status,200);
 const concurrent=await Promise.all(Array.from({length:8},()=>request(tenancy,'/api/tenancy/invitations/accept','POST',{token:concurrentInvite.body.token},{authorization:`Bearer ${created[0].token}`})));
 assert.ok(concurrent.filter(item=>item.status===200).length>=1);
 assert.ok(concurrent.every(item=>item.status===200||item.status===400));
 const finalMemberships=await request(tenancy,`/api/tenancy/internal/users/${created[0].id}/memberships`,'GET',null,{'x-internal-api-key':'synthetic-internal-key'});
 assert.equal(finalMemberships.status,200); assert.equal(finalMemberships.body.length,2);
 assert.equal(finalMemberships.body.filter(item=>item.tenantId===created[1].tenantId).length,1);
 const lostAccount={email:`lost-${run}@example.invalid`,password,fullName:'Pessoa sintÃƒÆ’Ã‚Â©tica perda',organization:{legalName:'ClÃƒÆ’Ã‚Â­nica sintÃƒÆ’Ã‚Â©tica perda',tradeName:'Teste perda',document:null}};
 const lostUser=await request(auth,'/api/auth/register','POST',lostAccount); assert.equal(lostUser.status,201);
 const lostInvite=await request(tenancy,`/api/tenancy/tenants/${created[0].tenantId}/invitations`,'POST',{email:lostAccount.email,role:'Member'},{authorization:`Bearer ${created[0].token}`}); assert.equal(lostInvite.status,200);
 let upstreamStatus=null, proxyError=null;
 const proxy=http.createServer(async (req,res)=>{
  try {
   if(req.method!=='POST'||req.url!=='/api/tenancy/invitations/accept') throw Error('Unexpected proxy request');
   const chunks=[]; for await(const chunk of req) chunks.push(chunk);
   const upstream=await fetch(new URL('/api/tenancy/invitations/accept',tenancy),{method:'POST',headers:{'content-type':'application/json',authorization:req.headers.authorization},body:Buffer.concat(chunks),signal:AbortSignal.timeout(12000)});
   await upstream.arrayBuffer(); upstreamStatus=upstream.status; res.socket.destroy();
  } catch(error) { proxyError=error.message; res.socket.destroy(); }
 });
 await new Promise((resolve,reject)=>{proxy.once('error',reject);proxy.listen(0,'127.0.0.1',resolve);});
 try {
  const address=proxy.address();
  await assert.rejects(fetch(`http://127.0.0.1:${address.port}/api/tenancy/invitations/accept`,{method:'POST',headers:{'content-type':'application/json',authorization:`Bearer ${lostUser.body.token}`},body:JSON.stringify({token:lostInvite.body.token}),signal:AbortSignal.timeout(12000)}));
 } finally { await new Promise(resolve=>proxy.close(resolve)); }
 assert.equal(proxyError,null); assert.equal(upstreamStatus,200);
 const lostReplay=await request(tenancy,'/api/tenancy/invitations/accept','POST',{token:lostInvite.body.token},{authorization:`Bearer ${lostUser.body.token}`}); assert.equal(lostReplay.status,200); assert.equal(lostReplay.body.tenantId,created[0].tenantId);
 const afterLoss=await request(tenancy,`/api/tenancy/internal/users/${lostUser.body.id}/memberships`,'GET',null,{'x-internal-api-key':'synthetic-internal-key'}); assert.equal(afterLoss.status,200);
 assert.equal(afterLoss.body.filter(item=>item.tenantId===created[0].tenantId).length,1);
 console.log('PASS synthetic registration, login, invitation acceptance, replay and isolation');
})().catch(error=>{console.error(error.message);process.exitCode=1});
