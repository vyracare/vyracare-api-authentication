# Integração experimental auth e tenancy

O workflow `dotnet11-auth-tenancy-rie.yml` publica os dois projetos .NET 11 e executa os bootstraps no emulador Lambda, usando somente dados sintéticos, MongoDB local e uma rede Docker interna. Ele não implanta serviços na AWS e não substitui o piloto no Lambda real.

O checkout privado do tenancy requer o segredo de repositório `TENANCY_READ_TOKEN`, restrito a `contents: read` desse repositório. Não use o segredo organizacional compartilhado ou coloque o valor no código, nos logs ou nos artefatos. A credencial deve ter expiração e processo de rotação. Um GitHub App limitado ao repositório, com emissão de token de instalação de curta duração, é preferível para uma integração permanente; sua configuração requer uma alteração específica no workflow.

Sem o segredo dedicado, o workflow falha antes do checkout privado. A action e a revisão do tenancy são fixadas por SHA; o checkout não deve persistir credenciais. O teste verifica também que não permaneceu cabeçalho de autenticação no Git local.
