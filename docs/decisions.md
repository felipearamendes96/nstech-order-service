# Decisões técnicas

Cada decisão traz o que foi escolhido, o que foi descartado e por quê. O enunciado está em [desafio.md](desafio.md).

## Resumo

- **Concorrência:** confirmar e cancelar bloqueiam no Postgres o pedido e depois os produtos, sempre na mesma ordem.
- **Regras:** ficam no Domain, em C# comum, e são testadas sem banco.
- **Estoque:** só a confirmação baixa, e só o cancelamento de um pedido confirmado devolve.
- **Limitações principais:** criar um pedido não reserva estoque, e um token acessa pedidos de qualquer cliente. As demais estão na [seção 5](#5-limitações-conhecidas).

## 1. Decisões

### .NET 10

O enunciado pede ".NET 8+". O suporte ao 8 e ao 9 terminou em 10/11/2026, e o 10 tem suporte longo até 14/11/2028. O custo é exigir o SDK 10 de quem for rodar os testes. O `docker compose up` não exige SDK.

### Quatro projetos, com as regras no Domain

As dependências apontam para dentro: `Application → Domain`, `Infrastructure → Application` e `Api → Application e Infrastructure`. A Api só usa a Infrastructure para montar a aplicação, ligar a configuração e reconhecer falha de banco. `LayerDependencyTests` falha se Domain ou Application passarem a depender de EF, Npgsql ou ASP.NET Core.

As escritas passam por um caso de uso. As leituras vão da rota direto para `IOrderQueries`, porque um caso de uso ali só repassaria a chamada.

- **Expor o `DbContext` à Application** seria mais curto, mas ela passaria a depender do EF e dos comandos de bloqueio.
- **MediatR** acrescentaria uma indireção sem uso real e tem licença comercial.

### Bloqueio de linha no Postgres

Confirmar e cancelar abrem uma transação, bloqueiam as linhas, aplicam a regra em memória e gravam. O funcionamento está na [seção 2](#2-concorrência).

| Alternativa | Por que não |
|---|---|
| `UPDATE` condicional (`… SET available = available - n WHERE available >= n`) | É correto e faz menos idas ao banco. Mas a regra de estoque iria para o SQL, só poderia ser testada com banco, e listar todos os produtos em falta ficaria mais difícil |
| Controle otimista por versão da linha | Quem perde a disputa precisa reler e tentar de novo. Com 20 confirmações do mesmo pedido, todas devem ter sucesso, o que exigiria um laço de tentativas |
| Isolamento `SERIALIZABLE` | Também exige repetir transações abortadas |
| Trava em memória | Deixa de funcionar com duas instâncias da API |

- **Custo:** as confirmações do mesmo produto entram em fila.
- **Sem nova tentativa automática:** a ordem fixa evita o travamento mútuo, e quem chamou pode repetir confirmar e cancelar com segurança.

### Produtos de exemplo inseridos por SQL

Depois das migrations, um `INSERT … ON CONFLICT (id) DO NOTHING` cria só os produtos que faltam, em todos os ambientes. Ele aguenta reinício e duas instâncias subindo juntas, sem tocar no estoque existente.

- **`HasData` do EF** poderia gerar, em uma migration futura, uma atualização sobre estoque já baixado.
- **Consultar e inserir em C#** falharia com duas instâncias subindo juntas.

### Minimal API

São seis rotas. Com controllers, o formato de erro automático do MVC teria de ser substituído. Aqui há um único ponto de tratamento.

O `id` da rota e os parâmetros da listagem chegam como texto e são convertidos pela aplicação. Assim, um valor malformado vira um 400 com o nome do campo, e não um 404 ou um erro sem corpo.

### Banco preparado na subida

`DatabaseInitializer` espera o banco, aplica as migrations e insere os produtos antes de a API abrir a porta. Funciona igual no Docker e fora dele. Se o prazo acabar, o processo encerra com a causa no log.

No contêiner, a API é o processo 1, que o Linux não deixa abortar. Sem cuidado, uma falha na subida deixava o processo preso, gastando CPU, em vez de encerrar. Por isso o `Program.cs` encerra o processo de forma explícita em qualquer falha não tratada.

### No máximo 1.000 itens por pedido

O enunciado não define limite. Sem ele, cada item inválido gerava mensagens próprias, e listas dentro do corpo de 1 MB esgotavam a memória: com a API limitada a 1 GB, 8 chamadas simultâneas de 200 mil itens vazios recebiam 500.

O limite conta as linhas enviadas, antes de somar produtos repetidos. Acima dele, a resposta é um 400 com uma só mensagem em `items`, sem conferir item a item. Até ele, cada item com problema continua indicado.

- **Só limitar as mensagens** evitaria a falta de memória, mas manteria pedidos enormes, que seguram por mais tempo os produtos bloqueados.
- **Custo:** quem precisar de mais de 1.000 linhas terá de dividir o pedido. O valor fica em `CreateOrderRequestValidator`.

### Exceções de domínio e um único tradutor para HTTP

Cada recusa de negócio é uma exceção com código estável, e `ApiExceptionHandler` converte todas para `application/problem+json` (RFC 9457). São poucas recusas, todas encerram a operação, e a exceção já desfaz a transação. Um tipo `Result<T>` exigiria tratamento repetido em cada passo.

### Valores de desenvolvimento marcados

A chave e a senha de demonstração começam com `dev-only-` e ficam só em `appsettings.Development.json`. Fora do ambiente `Development`, a API não sobe se elas faltarem ou tiverem esse prefixo. Assim, `docker compose up` funciona sem configurar nada, e a chave e a senha publicadas não valem fora de `Development`. A senha do banco não passa por essa conferência.

Gerar uma chave aleatória a cada subida invalidaria os tokens ao reiniciar e esconderia a falta de configuração.

### Token e credencial

- O token é assinado com HS256, único algoritmo aceito, e vale 60 minutos sem tolerância de relógio: a mesma API emite e confere.
- Usuário e senha são sempre comparados os dois, em tempo fixo. Nem a mensagem nem o tempo de resposta indicam qual parte falhou.

### Poucas bibliotecas, todas de licença livre

| Biblioteca | Para quê |
|---|---|
| EF Core e Npgsql | Persistência e migrations, exigidas pelo enunciado |
| JwtBearer e JsonWebTokens | Conferir e emitir o token |
| FluentValidation | Reunir todos os campos inválidos em uma resposta |
| xUnit, Testcontainers e Mvc.Testing | Testes com Postgres real e API em memória |

MediatR, AutoMapper e FluentAssertions ficaram fora, pela licença comercial e por falta de necessidade.

### Convenções

- Código em inglês, como os nomes do enunciado. Mensagens, documentação e nomes de teste em português.
- Tabelas e colunas em `snake_case`.
- Datas sempre em UTC e cortadas em microssegundos, a precisão do Postgres. Assim, o `createdAt` devolvido pode ser usado como `from` e `to` e encontra o próprio pedido.
- Quantidades repetidas são somadas em `long`. Em `int`, o estouro viraria um número negativo e passaria na conferência do estoque.

### Log

- `Microsoft.AspNetCore` fica em `Warning`. Em `Information`, a URL da listagem sairia no log com o identificador do cliente.
- `Microsoft.AspNetCore.DataProtection` fica em `Error`. O ASP.NET Core o carrega com a autenticação, mas a API não o usa, e seus avisos na subida confundiriam.
- `Microsoft.EntityFrameworkCore.Database.Command` fica em `None`. Na primeira subida, o EF registra como erro a consulta a uma tabela que ainda não existe. As falhas reais de banco continuam no log, registradas pela API.
- Recusas 4xx não geram log. Falhas 500 e 503 são registradas com a exceção.

## 2. Concorrência

### Sequência

| # | Comando ao confirmar | Observação |
|---|---|---|
| 1 | `BEGIN`, em `READ COMMITTED` | Quem esperava um bloqueio recebe a versão mais nova da linha |
| 2 | `SELECT * FROM orders WHERE id = @id FOR NO KEY UPDATE` | Espera se outra chamada estiver com o pedido |
| 3 | `SELECT … FROM order_items WHERE order_id = @id` | Os itens nunca mudam, então não precisam de bloqueio |
| 4 | `SELECT * FROM products WHERE id = ANY(@ids) ORDER BY id FOR NO KEY UPDATE` | Só se o pedido estiver `Placed` |
| 5 | `order.Confirm(stock)`, em memória | Confere todos os itens e só então baixa |
| 6 | `UPDATE` dos produtos e do pedido | Seguro, porque as linhas estão bloqueadas |
| 7 | `COMMIT` | Libera os bloqueios |

Cancelar segue os mesmos passos. Ele só bloqueia os produtos se o pedido estiver `Confirmed`, e o passo 5 devolve as quantidades.

### Regras que não podem ser quebradas

1. **Ordem fixa:** primeiro o pedido, depois os produtos por `id` crescente. Uma rota nova que bloqueie em outra ordem pode causar travamento mútuo.
2. **A primeira leitura já bloqueia.** Ler a linha antes, na mesma chamada, faz o EF devolver o valor antigo que tem em memória.
3. **Não compor as consultas de bloqueio** com `Where`, `Include` ou `SingleOrDefault`. O EF as embrulharia em uma subconsulta.
4. **`FOR NO KEY UPDATE`, e não `FOR UPDATE`.** Inserir um item pede um bloqueio leve no produto, por causa da chave estrangeira. O `FOR UPDATE` faria a criação de pedidos esperar as confirmações.

### O que acontece em cada disputa

| Disputa | Resultado |
|---|---|
| Várias confirmações do mesmo pedido | A primeira baixa. As outras esperam, leem `Confirmed` e respondem 200 |
| Vários cancelamentos do mesmo pedido | O primeiro devolve. Os outros leem `Canceled` e respondem 200 |
| Confirmar e cancelar, com confirmar antes | Confirma, e depois o cancelamento devolve. Os dois respondem 200 |
| Confirmar e cancelar, com cancelar antes | Cancela sem mexer no estoque. A confirmação recebe 409 `invalid_transition` |
| Pedidos diferentes pelas últimas unidades | Entram na fila do produto. Quando acaba, os demais recebem 409 `insufficient_stock` e continuam `Placed` |
| Pedidos com os mesmos produtos em ordem inversa | Um espera o outro no primeiro produto em comum, sem travamento mútuo |
| Cancelar um pedido e confirmar outro, com o mesmo produto | Vale a ordem de chegada ao produto. Uma confirmação recusada pode ser repetida depois da devolução |
| Criar e confirmar com o mesmo produto | Não se esperam |
| Consultar ou listar durante qualquer uma | Leitura não bloqueia nem espera bloqueio |

As duas últimas linhas tratam de bloqueios. Se a fila ocupar todas as conexões da API, criações e leituras também esperam, como explica a [seção 5](#5-limitações-conhecidas).

### Quando algo falha

- **Queda antes do `COMMIT`:** nada é gravado, e a resposta é 503.
- **Queda durante o `COMMIT`:** quem chamou não sabe se gravou. Repetir confirmar ou cancelar é seguro, porque a nova chamada lê a situação real.
- **Espera longa por um bloqueio:** acaba em 15 segundos (`Command Timeout`), com 503 e sem efeito.
- **Nenhuma conexão livre:** a espera acaba em 5 segundos (`Timeout`), com 503 e sem efeito.
- **Defeito futuro que fure os bloqueios:** a restrição `available_quantity >= 0` do banco impede estoque negativo.

### Como isso é provado

Disparar 20 chamadas juntas não garante que elas se cruzem. Nos testes em que isso importa, `LockGate` segura a linha disputada por uma conexão à parte, espera todas as chamadas ficarem paradas no bloqueio e só então a solta.

Para confirmar que os testes protegem de verdade, retirei cada proteção, uma por vez, e rodei `ConcurrencyTests` três vezes. Os testes que falharam foram os mesmos nas três:

| Proteção retirada | Testes que falharam | O que se viu |
|---|---|---|
| Bloqueio do pedido | `Vinte_confirmacoes…`, `Vinte_cancelamentos…`, `Confirmar_e_cancelar_juntos…` | Baixa e devolução repetidas. O estoque de 10 chegou a 67 |
| Bloqueio dos produtos | `Dez_pedidos_disputando…`, `Pedidos_com_os_mesmos_produtos…` | Os 10 pedidos foram confirmados com só 5 unidades |
| `ORDER BY` do bloqueio | `Confirmar_bloqueia…em_ordem_de_id`, `Cancelar_bloqueia…em_ordem_de_id` | O produto de maior `id` foi bloqueado antes |
| `FOR NO KEY UPDATE`, trocado por `FOR UPDATE` | `Criar_pedido_nao_espera_confirmacao…` | A criação ficou presa até o prazo do teste |

## 3. Desempenho da listagem

A listagem faz sempre duas consultas, a contagem e a página, e não carrega itens. Um teste confere esse número.

Com 100 mil pedidos de 1.000 clientes em um Postgres 17 descartável, executei com `EXPLAIN ANALYZE` consultas equivalentes às da aplicação:

| Filtro | Índice usado na página |
|---|---|
| Nenhum, ou só datas | `ix_orders_created_at_id` |
| Situação, com ou sem datas | `ix_orders_status_created_at_id` |
| Cliente | `ix_orders_customer_id_created_at_id` |
| Cliente e situação, com ou sem datas | `ix_orders_customer_id_created_at_id`. O Postgres lê os pedidos daquele cliente e descarta os de outra situação |

A primeira página de cada filtro levou menos de 2 ms. Repeti com 1 milhão de pedidos de 10 mil clientes, e ela continuou nesse patamar. O que cresce com o volume é:

- **A contagem.** Com um filtro restrito, ela usa os mesmos índices. Sem filtro, ou com um filtro que alcança boa parte dos pedidos, o Postgres prefere ler a tabela inteira. Isso ocorreu com `Confirmed`, que eram 70% dos pedidos, e, no volume maior, com um intervalo de 10 meses. Sem filtro, ela levou cerca de 9 ms com 100 mil pedidos e 45 ms com 1 milhão.
- **A página distante.** O Postgres percorre todos os pedidos que vai pular. Sem filtro, a última página levou cerca de 35 ms com 100 mil pedidos e de 0,7 a 1,1 s com 1 milhão.

São medidas de uma máquina, não metas.

## 4. Padrões adotados onde o enunciado não define

| Ponto | Padrão adotado |
|---|---|
| **PA01** Quem pede token | Uma credencial de demonstração, vinda da configuração. Token de 60 minutos, sem renovação |
| **PA02** Subir sem configurar, sem segredo no código | Valores `dev-only-`, recusados fora de desenvolvimento |
| **PA03** Alcance do token | Representa um sistema confiável, que opera pedidos de qualquer cliente |
| **PA04** Moeda | Cada produto tem uma moeda, e o pedido só aceita produtos na própria moeda. Sem conversão. Código que não tem três letras é 400; código de outra moeda é 422 |
| **PA05** Falta de estoque ao confirmar | O pedido continua `Placed` e pode ser confirmado depois ou cancelado |
| **PA06** Produto repetido no pedido | As quantidades são somadas em um item, e o estoque é conferido pela soma |
| **PA07** Cliente | UUID obrigatório e não zerado, sem consulta a cadastro |
| **PA08** Listagem | 20 por página, no máximo 100, mais recentes primeiro e desempate por `id`. A resposta traz os totais |
| **PA09** Datas | Extremos incluídos e UTC quando não há fuso. `to` só com data vale até o fim do dia. Início depois do fim é recusado |
| **PA10** Erros | Formato único, com `code` estável e mensagem em português. Os códigos estão no [README](../README.md#erros) |
| **PA11** `Draft` | Situação reconhecida no filtro e sem uso |
| **PA12** Produtos de exemplo | Cinco, com identificadores fixos. Reiniciar cria só os que faltam e não altera estoque |
| **PA13** Pré-requisitos dos testes | SDK do .NET 10 e Docker. Sem Docker, os testes falham em vez de serem ignorados |
| **PA14** Meta de desempenho | Não há meta de tempo. Número fixo de consultas e filtros com índice |
| **PA15** Base legal e retenção | **Pendente.** Esta entrega usa só dados fictícios |

## 5. Limitações conhecidas

- **Criar não reserva estoque.** A criação confere o disponível, mas não guarda as unidades. Dois pedidos `Placed` podem, somados, passar do estoque, e o segundo a confirmar é recusado.
- **Criar não é idempotente.** Repetir `POST /orders` cria outro pedido. O enunciado só pede idempotência em confirmar e cancelar.
- **O token acessa pedidos de qualquer cliente.** Restringir por cliente exigiria levá-lo no token e filtrar todas as consultas.
- **Fila por produto.** Um produto muito vendido serializa as próprias confirmações. Cada chamada na fila segura uma das 50 conexões da API. Com mais de 50 chamadas presas, as outras rotas de pedidos também esperam, inclusive as consultas, e recebem 503 se nenhuma conexão se liberar em 5 segundos. O estoque continua correto. Com meta de volume, vale reavaliar o `UPDATE` condicional ou separar conexões para leitura.
- **Migrations na subida.** Com várias instâncias em produção, convém aplicá-las em um passo de publicação. Se o banco ainda não existir, instâncias que sobem juntas podem tentar criá-lo ao mesmo tempo, e uma delas pode encerrar com erro.
- **Contagem total e páginas distantes.** Ficam mais lentas conforme os pedidos aumentam, como mostra a [seção 3](#3-desempenho-da-listagem). Evitar isso mudaria o contrato, com total opcional ou paginação por cursor.
- **Corpo de até 1 MB.** A API lê o corpo inteiro antes de contar os itens, e em `POST /auth/token` isso ocorre sem token. Dezenas de envios simultâneos e contínuos desse tamanho a deixam lenta e podem causar 503.
- **Tentativas de senha sem limite nem registro.** `POST /auth/token` aceita tentativas seguidas sem bloquear, e as recusas não vão para o log. Também não há tamanho mínimo de senha. A proteção depende de uma senha longa e aleatória.
- **Compose só para uso local.** Ele abre a API para a rede do computador, com credencial e chave públicas. Quem alcançar a porta pode operar pedidos e até assinar os próprios tokens. A recusa dos valores `dev-only-` não ajuda, porque o Compose fixa o ambiente `Development`.
- **Conta do banco com poder total.** No Compose, `orders` é superusuária, como é padrão na imagem do Postgres. Em uso real, convém uma conta restrita, que ainda precisa criar tabelas enquanto as migrations rodarem na subida.
- **Erros fora do padrão.** Um `charset` desconhecido no `Content-Type` recebe 500, e não 415, e grava no log uma exceção com o texto enviado, mesmo sem token. E o que o servidor HTTP recusa antes da aplicação, como `%00` no caminho, vem sem corpo.
- **Sem HTTPS no contêiner.** Em uso real, a API precisa ficar atrás de um proxy com TLS.
- **Dado pessoal.** O identificador do cliente liga compras a uma pessoa. Base legal, prazo de retenção e direitos do titular precisam ser definidos antes de qualquer uso com clientes reais.
