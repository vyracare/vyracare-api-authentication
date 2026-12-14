const {spawn} = require('node:child_process');
const proxy = spawn(process.execPath, ['/scripts/lambda_auth_http_proxy.cjs'], {stdio:'inherit'});
proxy.once('error', error => { console.error(error.message); process.exit(1); });
setTimeout(() => {
  const smoke = spawn(process.execPath, ['/app/auth-tenancy-rie-smoke.cjs'], {stdio:'inherit'});
  smoke.once('error', error => { console.error(error.message); proxy.kill(); process.exit(1); });
  smoke.once('exit', code => { proxy.kill(); process.exit(code ?? 1); });
}, 1000);
