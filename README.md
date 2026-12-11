# nstech-order-service

API REST de pedidos com itens e controle de estoque, em .NET 10, EF Core e Postgres. Resolve o desafio descrito em [docs/desafio.md](docs/desafio.md).

- Um pedido nasce `Placed`. Confirmar baixa o estoque; cancelar devolve o que foi baixado.
- Confirmar e cancelar podem ser repetidos e chamados ao mesmo tempo: o estoque nunca fica negativo nem se move duas vezes.
- As decisões técnicas, com alternativas e motivos, estão em [docs/decisions.md](docs/decisions.md).
- Para uma visão resumida da solução e dos testes, consulte o [guia técnico](docs/guia-tecnico.md).
- A [documentação completa](docs/documentacao-completa.md) inclui autenticação, instruções de teste e as telas da validação; também está disponível em [PDF](docs/Documentacao-nstech-challenge.pdf).

## Rodar com Docker

Só precisa do Docker com Compose.

```bash
docker compose up
```

Esse comando constrói a imagem, sobe o Postgres, aplica as migrations, cria os produtos de exemplo e abre a API em `http://localhost:8080`. Ela está pronta quando o log mostra `Banco pronto` e `Application started`. A primeira vez demora mais, por causa do download das imagens.

**Use em uma rede de confiança.** O Compose abre a porta da API para toda a rede, não só para este computador, e a credencial de demonstração é pública. O banco só aceita conexões deste computador.

Para parar, use `Ctrl+C` ou `docker compose down`. Os dados continuam guardados. Depois de mudar o código, use `docker compose up --build`.

## Rodar fora do contêiner

Precisa do [SDK do .NET 10](https://dotnet.microsoft.com/download/dotnet/10.0) e do Docker, usado só para o banco.

Se a API do passo anterior estiver no ar, pare-a antes com `docker compose stop api`, porque as duas usam a porta 8080.

```bash
docker compose up -d db
dotnet run --project src/OrderService.Api
```

A API abre no mesmo endereço, `http://localhost:8080`, com o mesmo preparo do banco.

## Testar

Precisa do SDK do .NET 10 e do Docker em execução. Não é preciso subir o ambiente: os testes criam e removem os próprios bancos.

```bash
dotnet test
```

- `OrderService.UnitTests`: regras de negócio, validação e dependência entre camadas, sem banco e sem servidor.
- `OrderService.IntegrationTests`: as seis rotas, a concorrência, a subida e a queda do banco, com Postgres real.

Sem Docker, os testes de integração falham com uma mensagem que aponta o motivo. Nenhum é ignorado.

## Usar

### Dados de demonstração

A credencial é `demo` / `dev-only-password` e só vale no ambiente de desenvolvimento.

| Produto | Identificador | Preço | Moeda | Estoque inicial |
|---|---|---|---|---|
| A | `0a000000-0000-4000-8000-000000000001` | 10,00 | BRL | 10 |
| B | `0a000000-0000-4000-8000-000000000002` | 25,50 | BRL | 5 |
| C | `0a000000-0000-4000-8000-000000000003` | 100,00 | BRL | 1 |
| D | `0a000000-0000-4000-8000-000000000004` | 7,90 | BRL | 0 |
| E | `0a000000-0000-4000-8000-000000000005` | 15,00 | USD | 10 |

O cliente (`customerId`) é qualquer UUID, porque não há cadastro de clientes. Use só dados fictícios.

### Passo a passo com curl

Os comandos guardam o token e o pedido em variáveis. Execute-os no mesmo terminal, em bash ou zsh. O mesmo fluxo, com as recusas, está em [docs/requests.http](docs/requests.http).

**1. Obter o token**, válido por 60 minutos:

```bash
TOKEN=$(curl -s http://localhost:8080/auth/token \
  -H "Content-Type: application/json" \
  -d '{"username":"demo","password":"dev-only-password"}' \
  | sed -E 's/.*"accessToken":"([^"]+)".*/\1/')
echo "$TOKEN"
```

**2. Criar um pedido** com 3 unidades de A e 2 de B, total 81,00:

```bash
ORDER=$(curl -s http://localhost:8080/orders \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -d '{
        "customerId": "5b0c6f0e-3c53-4a53-9d0f-0a3b7b1f9a10",
        "currency": "BRL",
        "items": [
          { "productId": "0a000000-0000-4000-8000-000000000001", "quantity": 3 },
          { "productId": "0a000000-0000-4000-8000-000000000002", "quantity": 2 }
        ]
      }' | sed -E 's/^\{"id":"([^"]+)".*/\1/')
echo "$ORDER"
```

**3. Consultar:**

```bash
curl -s http://localhost:8080/orders/$ORDER -H "Authorization: Bearer $TOKEN"
```

**4. Confirmar.** Repetir devolve o mesmo resultado, sem nova baixa:

```bash
curl -s -X POST http://localhost:8080/orders/$ORDER/confirm -H "Authorization: Bearer $TOKEN"
```

**5. Cancelar.** Devolve o estoque e também pode ser repetido:

```bash
curl -s -X POST http://localhost:8080/orders/$ORDER/cancel -H "Authorization: Bearer $TOKEN"
```

**6. Listar**, com todos os filtros opcionais:

```bash
curl -s "http://localhost:8080/orders?customerId=5b0c6f0e-3c53-4a53-9d0f-0a3b7b1f9a10&status=Canceled&from=2026-01-01T00:00:00Z&page=1&pageSize=10" \
  -H "Authorization: Bearer $TOKEN"
```

### Rotas

| Rota | O que faz | Sucesso |
|---|---|---|
| `POST /auth/token` | Troca a credencial por um token JWT. É a única rota pública | 200 |
| `POST /orders` | Cria um pedido `Placed`, com preço do catálogo. Confere o estoque, mas não o reserva | 201 |
| `POST /orders/{id}/confirm` | Baixa o estoque de todos os itens ou de nenhum | 200 |
| `POST /orders/{id}/cancel` | Cancela e devolve o que foi baixado | 200 |
| `GET /orders/{id}` | Devolve o pedido com os itens | 200 |
| `GET /orders` | Lista os pedidos, mais recentes primeiro, sem os itens | 200 |

O mesmo produto em mais de uma linha vira um item só, com a soma das quantidades. Cada pedido aceita até 1.000 linhas em `items`, contadas antes dessa soma. Acima disso, a resposta é 400 `invalid_request`.

`quantity` é um número inteiro maior que zero. O mesmo número escrito como texto, como `"3"`, também é aceito.

### Filtros da listagem

| Parâmetro | Aceita | Se não informado |
|---|---|---|
| `customerId` | UUID | todos |
| `status` | `Draft`, `Placed`, `Confirmed` ou `Canceled` | todos |
| `from`, `to` | `2026-12-09` ou `2026-12-09T18:00:00Z`, com os extremos incluídos | sem limite |
| `page` | a partir de 1 | 1 |
| `pageSize` | de 1 a 100 | 20 |

- A resposta traz `items`, `page`, `pageSize`, `totalItems` e `totalPages`. Uma página além da última vem com `items` vazio.
- Um parâmetro vazio, como `status=`, vale como não informado.
- Sem fuso, a data é UTC. `to` só com data vale até o fim daquele dia.
- Prefira datas com `Z`. Em um fuso como `+03:00`, o `+` precisa ser escrito como `%2B` na URL.
- Nenhum pedido passa por `Draft`, então esse filtro devolve uma lista vazia.

### Erros

Os erros usam `application/problem+json`, com as exceções descritas no fim desta seção. Programas devem usar o campo `code`, que é estável; `detail` é a mensagem para pessoas.

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.10",
  "title": "Conflict",
  "status": 409,
  "detail": "Estoque insuficiente para: 0a000000-0000-4000-8000-000000000003.",
  "code": "insufficient_stock",
  "productIds": ["0a000000-0000-4000-8000-000000000003"],
  "traceId": "00-…"
}
```

| Status | `code` | Quando |
|---|---|---|
| 400 | `invalid_request` | Entrada inválida. O campo `errors` diz o que corrigir |
| 401 | `invalid_credentials` | Usuário ou senha errados ou ausentes |
| 401 | `unauthenticated` | Token ausente, adulterado ou vencido |
| 404 | `order_not_found` | O pedido não existe |
| 409 | `insufficient_stock` | Falta estoque, na criação ou na confirmação. `productIds` lista os produtos |
| 409 | `invalid_transition` | Confirmar um pedido cancelado |
| 422 | `product_not_found` | Produto fora do catálogo |
| 422 | `currency_mismatch` | A moeda do pedido não é a do produto |
| 500 | `unexpected_error` | Falha inesperada |
| 503 | `service_unavailable` | Banco indisponível, ou espera longa demais por um bloqueio ou uma conexão. Confirmar e cancelar podem ser repetidos com segurança |

Erros do próprio protocolo usam o mesmo formato: `route_not_found` (404), `method_not_allowed` (405), `payload_too_large` (413, corpo acima de 1 MB), `unsupported_media_type` (415) e `request_rejected` (outros).

Exceções:

- **Sem corpo:** o servidor HTTP recusa algumas requisições antes de elas chegarem à aplicação e devolve só o status. Acontece com `%00` no caminho da URL (400), URL longa demais (414) e cabeçalhos grandes demais (431).
- **`charset` desconhecido no `Content-Type`:** recebe 500 `unexpected_error`, embora o problema esteja na requisição, e repetir não resolve. Envie `application/json`, sem `charset` ou com `utf-8`.

### Ver o estoque

Não há rota de produtos. Consulte direto no banco:

```bash
docker compose exec db psql -U orders -d orders -c "SELECT id, unit_price, currency, available_quantity FROM products ORDER BY id"
```

### Recomeçar do zero

Reiniciar preserva pedidos e estoque. Para apagar tudo e voltar ao estoque inicial:

```bash
docker compose down -v
docker compose up
```

Desfazer a migration inicial tem o mesmo efeito: apaga as três tabelas e todos os pedidos.

## Configurar

Em variável de ambiente, troque `:` por `__`, como em `Jwt__SigningKey`.

| Nome | Padrão | Uso |
|---|---|---|
| `ConnectionStrings:OrderDb` | só em desenvolvimento | Conexão com o Postgres |
| `Jwt:SigningKey` | só em desenvolvimento | Chave que assina os tokens, com ao menos 32 bytes |
| `Jwt:Issuer`, `Jwt:Audience` | `order-service`, `order-service-clients` | Emissor e público do token |
| `Jwt:ExpirationMinutes` | 60 | Validade do token |
| `Auth:Username`, `Auth:Password` | só em desenvolvimento | Credencial que pode pedir token |
| `Database:StartupTimeoutSeconds` | 60 | Quanto a API espera pelo banco na subida |
| `API_PORT`, `DB_PORT` | 8080, 5432 | Portas no computador, só no Compose |

No Compose, `Jwt__SigningKey`, `Auth__Username`, `Auth__Password`, `API_PORT` e `DB_PORT` podem vir do terminal ou de um arquivo `.env`, que o Git ignora.

**Fora de desenvolvimento**, a API não sobe sem chave e credencial próprias, e recusa chave ou senha de acesso que comece com `dev-only-`. Defina `ASPNETCORE_ENVIRONMENT=Production`, a conexão, a chave e a credencial. Na conexão, mantenha `Timeout=5;Command Timeout=15;Maximum Pool Size=50`, que limitam a espera por uma conexão, a espera por um bloqueio e o número de conexões. `GSS Encryption Mode=Disable` só evita um aviso sobre Kerberos no log.

A API não confere estes pontos, que ficam com quem a publica:

- **Senha de acesso:** use uma longa e aleatória. Não há tamanho mínimo nem limite de tentativas.
- **Banco:** use uma conta e uma senha próprias. A recusa de `dev-only-` não vale para a conexão, e a conta `orders` do Compose é superusuária.
- **Compose:** não use o `docker-compose.yml` em um servidor. Ele fixa o ambiente `Development`, que aceita a chave e a senha publicadas aqui.

**Não aumente o nível de log de `Microsoft.AspNetCore`.** Em `Information`, ele registra a URL da listagem, que pode conter o identificador do cliente.

## Organização

```text
src/
  OrderService.Domain/          regras de pedido e estoque, sem dependências
  OrderService.Application/     casos de uso e contratos com a persistência
  OrderService.Infrastructure/  EF Core, migrations, bloqueios e emissão do token
  OrderService.Api/             rotas, validação, autenticação e formato de erro
tests/
  OrderService.UnitTests/
  OrderService.IntegrationTests/
```

Para mudar o esquema, altere o mapeamento e gere uma migration. Precisa da ferramenta `dotnet-ef`, instalada com `dotnet tool install --global dotnet-ef`:

```bash
dotnet restore
dotnet ef migrations add NomeDaMudanca \
  --project src/OrderService.Infrastructure \
  --startup-project src/OrderService.Api \
  --output-dir Persistence/Migrations
```

## Problemas comuns

| Sintoma | Causa e solução |
|---|---|
| `port is already allocated` ou `address already in use` | A porta 8080 ou 5432 está ocupada. Use outras: `API_PORT=8081 DB_PORT=5440 docker compose up` |
| A API local não acha o banco depois de mudar `DB_PORT` | Passe a mesma porta na conexão, com a variável `ConnectionStrings__OrderDb`. O valor padrão está em `src/OrderService.Api/appsettings.Development.json` |
| `Cannot connect to the Docker daemon` no Compose, ou `Failed to connect to Docker endpoint` nos testes | O Docker não está em execução |
| `relation "__EFMigrationsHistory" does not exist` no log do banco | Esperado na primeira subida: é o EF conferindo se já há migrations aplicadas |
| `buildx Docker CLI plugin not found` ao construir | Só um aviso. A imagem é construída do mesmo jeito |
| `A compatible .NET SDK was not found` | Falta o SDK do .NET 10. `docker compose up` funciona sem ele |
| A API encerra com `Configure Jwt:SigningKey` ou mensagem parecida | Ela está fora do ambiente de desenvolvimento e falta a configuração citada |
| A API encerra com `password authentication failed` | O volume foi criado com outra senha. Recomece do zero, o que apaga os dados |
