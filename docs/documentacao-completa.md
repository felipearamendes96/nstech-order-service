# Documentação técnica — Order Service

Este projeto implementa o [desafio técnico](desafio.md) de uma API de pedidos com controle de estoque. A documentação completa, exemplos adicionais e solução de problemas estão no [README](../README.md). As escolhas de arquitetura e seus compromissos estão em [decisions.md](decisions.md).

## Tecnologias

- **.NET 10 e ASP.NET Core Minimal API:** aplicação HTTP e endpoints REST.
- **PostgreSQL 17, Entity Framework Core e Npgsql:** persistência, transações e migrations.
- **JWT Bearer:** autenticação das rotas de pedidos; tokens assinados com HS256.
- **FluentValidation:** validação das requisições.
- **xUnit e Testcontainers:** testes de regras e testes de integração com PostgreSQL real.
- **Docker e Docker Compose:** execução da API e do banco em contêineres.

## Organização e regras

A solução está dividida em `Domain` (regras e entidades), `Application` (casos de uso e interfaces), `Infrastructure` (acesso ao banco e emissão de token) e `Api` (rotas, autenticação e erros HTTP). As dependências apontam para as camadas internas.

Um pedido é criado em `Placed` após validar produtos, quantidades e estoque disponível. A criação não reserva o estoque: ele é baixado na confirmação, que pode falhar se outra operação consumir o saldo antes. O cancelamento de um pedido confirmado devolve o estoque. Confirmar e cancelar são idempotentes. Transações e bloqueios de linha no PostgreSQL coordenam operações concorrentes.

Na inicialização, a aplicação aplica as migrations e insere produtos de exemplo que ainda não existam, sem alterar os produtos já cadastrados.

## Autenticação obrigatória

Todas as rotas `/orders` exigem um token JWT válido: criar, listar, consultar, confirmar e cancelar. Sem token, ou com token inválido ou expirado, a API responde **401 Unauthorized**. A página inicial de apresentação e `POST /auth/token` são públicas; o login exige usuário e senha válidos e retorna um `accessToken` que expira em 60 minutos.

Envie o token em cada chamada protegida no cabeçalho `Authorization: Bearer <accessToken>`. No ambiente local, as credenciais de exemplo estão na seção de teste manual. Na demonstração publicada, peça o usuário e a senha ao responsável pela instalação; as credenciais locais não funcionam nela. Não inclua senhas ou tokens em repositórios, capturas ou mensagens públicas.

Exemplo de acesso à demonstração publicada (substitua os valores pelos seus, sem os símbolos `<` e `>`):

```bash
curl -X POST https://nstech.179.199.138.179.sslip.io/auth/token \
  -H 'Content-Type: application/json' \
  -d '{"username":"<USUARIO>","password":"<SENHA>"}'

curl https://nstech.179.199.138.179.sslip.io/orders \
  -H 'Authorization: Bearer <ACCESS_TOKEN>'
```

O token representa uma credencial compartilhada da API e permite operar pedidos de qualquer cliente; não há isolamento por cliente nesta demonstração.

## Executar localmente

Pré-requisito: Docker com Compose em execução. Na raiz do repositório:

```bash
docker compose up --build
```

Aguarde as mensagens `Banco pronto` e `Application started`. A API estará em `http://localhost:8080`. O Compose é destinado a demonstração em rede confiável: ele expõe a API na rede e usa credenciais públicas de desenvolvimento. Para parar, execute `docker compose down`; os dados persistem no volume do banco.

## Testes automatizados

Com o SDK .NET 10 e o Docker em execução:

```bash
dotnet test
```

Os testes unitários verificam regras, validações e dependências entre camadas. Os de integração iniciam bancos PostgreSQL isolados com Testcontainers e verificam a API, persistência, concorrência e cenários de falha. Não é necessário iniciar a aplicação pelo Compose antes de executar os testes. Sem Docker, os testes de integração falham por indisponibilidade do ambiente.

Para rodar somente os unitários:

```bash
dotnet test tests/OrderService.UnitTests/OrderService.UnitTests.csproj
```

## Teste manual

Os exemplos abaixo usam a instalação local e o usuário de demonstração `demo` / `dev-only-password`. Não são as credenciais da instalação publicada.

1. Obtenha um token:

   ```bash
   curl -s http://localhost:8080/auth/token \
     -H 'Content-Type: application/json' \
     -d '{"username":"demo","password":"dev-only-password"}'
   ```

2. Copie o valor `accessToken` da resposta para a variável `TOKEN` no terminal e crie um pedido:

   ```bash
   TOKEN='COLE_O_ACCESS_TOKEN_AQUI'
   curl -s http://localhost:8080/orders \
     -H "Authorization: Bearer $TOKEN" \
     -H 'Content-Type: application/json' \
     -d '{"customerId":"5b0c6f0e-3c53-4a53-9d0f-0a3b7b1f9a10","currency":"BRL","items":[{"productId":"0a000000-0000-4000-8000-000000000001","quantity":1}]}'
   ```

3. Copie o `id` retornado para `ORDER` e experimente consultar, confirmar e cancelar:

   ```bash
   ORDER='COLE_O_ID_AQUI'
   curl -s http://localhost:8080/orders/$ORDER -H "Authorization: Bearer $TOKEN"
   curl -s -X POST http://localhost:8080/orders/$ORDER/confirm -H "Authorization: Bearer $TOKEN"
   curl -s -X POST http://localhost:8080/orders/$ORDER/cancel -H "Authorization: Bearer $TOKEN"
   ```

A listagem está em `GET /orders` e aceita `customerId`, `status`, `from`, `to`, `page` e `pageSize`. Mais exemplos, erros e identificadores de produtos estão no [README](../README.md) e em [requests.http](requests.http).

## Segurança e limites

As cinco rotas de pedidos exigem token válido. A demonstração usa uma credencial configurada para a API inteira: um token válido pode acessar pedidos de qualquer cliente. Isso atende ao modelo de demonstração entre sistemas confiáveis, mas uma aplicação com usuários finais precisa definir e implementar autorização por cliente. A rota de emissão de token não tem limite de tentativas. Use dados fictícios e credenciais próprias fora do ambiente de desenvolvimento.

A versão publicada para demonstração está em [nstech.179.199.138.179.sslip.io](https://nstech.179.199.138.179.sslip.io/). As credenciais da instalação publicada devem ser obtidas com o responsável e não fazem parte do repositório.

## Telas e evidências da validação

As imagens a seguir foram extraídas do relatório de validação de **10 de dezembro de 2026**. Elas mostram um painel auxiliar desenvolvido para testar a API; o desafio entregue é uma API e não inclui esse painel como interface do produto. O painel exibe os pedidos e as respostas HTTP, além de consultar o estoque no banco. As capturas registram dados fictícios e o estado observado naquela execução; não representam uma nova execução dos testes.

### 1. Acesso sem autenticação

A listagem de pedidos sem token foi recusada com **401**. Nenhum pedido foi retornado.

![Listagem de pedidos recusada sem autenticação](imagens-validacao/01-sem-token.jpg)

### 2. Obtenção do token

Com a credencial local de demonstração, `POST /auth/token` retornou **200** e um token com validade de 60 minutos. O painel oculta a senha e mostra apenas parte do token.

![Login e resposta da emissão do token](imagens-validacao/02-token.jpg)

### 3. Criação de pedido

Foram solicitadas 3 unidades do produto A a R$ 10,00 e 2 do produto B a R$ 25,50. A resposta foi **201**, com total de **R$ 81,00** e situação `Placed`. O estoque permaneceu intacto, pois a baixa ocorre na confirmação.

![Criação de pedido com dois produtos e total de 81 reais](imagens-validacao/03-criar.jpg)

### 4. Confirmação do pedido

A confirmação retornou **200** e alterou a situação para `Confirmed`. O estoque de A passou de 10 para 7 e o de B, de 5 para 3.

![Confirmação do pedido com baixa do estoque](imagens-validacao/04-confirmar.jpg)

### 5. Confirmação repetida

A segunda chamada também retornou **200**, sem fazer nova baixa. Esse comportamento é a idempotência da confirmação.

![Confirmação repetida sem nova baixa de estoque](imagens-validacao/05-confirmar-de-novo.jpg)

### 6. Cancelamento do pedido confirmado

O cancelamento retornou **200**, mudou a situação para `Canceled` e devolveu as unidades ao estoque: A voltou para 10 e B para 5.

![Cancelamento do pedido com devolução ao estoque](imagens-validacao/06-cancelar.jpg)

### 7. Cancelamento repetido

A repetição retornou **200** sem devolver o estoque uma segunda vez. Esse comportamento é a idempotência do cancelamento.

![Cancelamento repetido sem alterar o estoque novamente](imagens-validacao/07-cancelar-de-novo.jpg)

### 8. Transição inválida

Uma tentativa de confirmar um pedido já cancelado retornou **409**, com a razão da recusa na resposta.

![Tentativa recusada de confirmar pedido cancelado](imagens-validacao/08-confirmar-cancelado.jpg)

### 9. Quantidade acima do estoque

O pedido de 11 unidades de A, quando havia 10 disponíveis, recebeu **409**. O pedido não foi criado e o estoque permaneceu igual.

![Pedido recusado por estoque insuficiente](imagens-validacao/09-acima-do-estoque.jpg)

### 10. Quantidade inválida

O envio de quantidade negativa recebeu **400**, identificando o campo e a regra violada. A recusa não alterou o estoque.

![Pedido com quantidade negativa recusado](imagens-validacao/10-quantidade-negativa.jpg)

### 11. Confirmações simultâneas do mesmo pedido

Trinta chamadas simultâneas confirmaram o mesmo pedido com duas unidades de A. Todas retornaram **200** e o estoque caiu apenas uma vez, de 10 para 8.

![Trinta confirmações simultâneas com uma única baixa](imagens-validacao/11-disputa-mesmo-pedido.jpg)

### 12. Pedidos concorrendo pelo mesmo estoque

Trinta pedidos diferentes disputaram cinco unidades do produto B. Cinco foram confirmados e 25 receberam **409**; o estoque terminou em zero, sem ficar negativo.

![Pedidos simultâneos disputando cinco unidades](imagens-validacao/12-disputa-ultimas-unidades.jpg)

### 13. Listagem filtrada — primeira página

O filtro por situação `Confirmed` encontrou seis pedidos. Com cinco resultados por página, a primeira página apresentou cinco deles.

![Filtro de pedidos confirmados na primeira página](imagens-validacao/13-filtro.jpg)

### 14. Listagem filtrada — segunda página

A segunda página apresentou o sexto pedido, completando o resultado filtrado.

![Segunda página da listagem filtrada](imagens-validacao/14-pagina-2.jpg)

## Resultado e limites da validação anterior

O relatório original registra **71 verificações próprias** contra PostgreSQL real e **199 testes automatizados** aprovados: 82 unitários e 117 de integração. Esses números são históricos, da validação de 10 de dezembro, e não afirmam que toda a suíte foi refeita nesta publicação. Na preparação mais recente, os 82 testes unitários passaram e o fluxo principal foi conferido na instalação publicada; os testes de integração locais não foram refeitos porque o Docker local estava indisponível.

O relatório identificou uma vulnerabilidade em `Microsoft.Bcl.Cryptography` 10.0.2. A dependência foi atualizada para **10.0.16** na branch de entrega e na instalação publicada. Permanecem como limitações conhecidas: requisição com `charset` desconhecido pode retornar 500; não há limitação de tentativas no login; o Compose de desenvolvimento publica a API na rede; e o teste de paginação não comprova o desempate entre registros com a mesma data. O limite de corpo é 1 MB. Consulte [decisions.md](decisions.md) para mais detalhes e compromissos da solução.
