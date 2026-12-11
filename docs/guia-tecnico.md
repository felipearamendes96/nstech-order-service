# Guia técnico — Order Service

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
