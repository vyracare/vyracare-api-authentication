// Test-only proxy, reachable solely inside the isolated Docker network.
const http = require('node:http');
http.createServer(async (req, res) => {
  const url = new URL(req.url, 'http://tenancy:51907');
  if (!url.pathname.startsWith('/api/tenancy/internal/')) { res.writeHead(404).end(); return; }
  const chunks = [];
  for await (const chunk of req) chunks.push(chunk);
  const event = {version:'2.0',routeKey:`${req.method} ${url.pathname}`,rawPath:url.pathname,
    rawQueryString:url.search.slice(1),headers:req.headers,
    requestContext:{http:{method:req.method,path:url.pathname,protocol:'HTTP/1.1',sourceIp:'127.0.0.1'}},isBase64Encoded:false};
  if (chunks.length) event.body = Buffer.concat(chunks).toString('utf8');
  try {
    const response = await fetch('http://127.0.0.1:8080/2015-03-31/functions/function/invocations', {
      method:'POST',headers:{'content-type':'application/json'},body:JSON.stringify(event),signal:AbortSignal.timeout(30000)
    });
    const result = await response.json();
    const body = Buffer.from(result.body || '', result.isBase64Encoded ? 'base64' : 'utf8');
    const headers = {...result.headers};
    for (const key of Object.keys(headers)) if (['content-length','transfer-encoding','connection'].includes(key.toLowerCase())) delete headers[key];
    res.writeHead(result.statusCode, headers).end(body);
  } catch (error) { console.error(error.message); res.writeHead(502).end(); }
}).listen(51907, '0.0.0.0');
