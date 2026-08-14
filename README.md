# Korp — Sistema de Emissão de Notas Fiscais

Sistema de emissão de notas fiscais com controle de estoque, construído em arquitetura de microsserviços.

Projeto técnico desenvolvido para processo seletivo da Korp.

---

## Arquitetura

```
                    ┌─────────────────┐
                    │     Angular     │
                    │  localhost:4200 │
                    └────────┬────────┘
                             │ HTTP
              ┌──────────────┴──────────────┐
              │                             │
     ┌────────▼─────────┐         ┌─────────▼────────┐
     │   Estoque.Api    │◄────────│ Faturamento.Api  │
     │      :7261       │  HTTP   │      :7111       │
     └────────┬─────────┘         └─────────┬────────┘
              │                             │
     ┌────────▼─────────┐         ┌─────────▼────────┐
     │  Postgres :5432  │         │  Postgres :5433  │
     │     estoque      │         │   faturamento    │
     └──────────────────┘         └──────────────────┘
```

Dois microsserviços independentes, **cada um com seu próprio banco de dados**. O Faturamento não acessa a base do Estoque — toda comunicação é feita via HTTP, com resiliência (retry e circuit breaker).

| Serviço | Responsabilidade |
|---|---|
| **Estoque** | Cadastro de produtos e controle de saldo |
| **Faturamento** | Emissão, listagem e impressão de notas fiscais |

---

## Stack

**Backend**

- .NET 10 — ASP.NET Core Minimal APIs
- Entity Framework Core 10 + Npgsql
- PostgreSQL 17
- Microsoft.Extensions.Http.Resilience (Polly v8)
- OpenAPI + Swagger UI

**Frontend**

- Angular 22 (standalone, zoneless)
- Angular Material
- RxJS

**Infraestrutura**

- Docker Compose

---

## Pré-requisitos

- [.NET SDK 10](https://dotnet.microsoft.com/download)
- [Node.js 24.15+](https://nodejs.org)
- [Docker Desktop](https://www.docker.com/products/docker-desktop)
- Angular CLI: `npm install -g @angular/cli`

---

## Como executar

### 1. Subir os bancos de dados

Na raiz do projeto:

```bash
docker compose up -d
```

Verifique que os dois containers subiram:

```bash
docker ps
```

### 2. Aplicar as migrations

Na raiz do projeto:

```bash
dotnet tool install --global dotnet-ef

dotnet ef database update --project backend/Estoque.Api
dotnet ef database update --project backend/Faturamento.Api
```

### 3. Subir os microsserviços

```bash
dotnet run --project backend/Estoque.Api
dotnet run --project backend/Faturamento.Api
```

Cada comando em um terminal separado.

> Pelo Visual Studio: abra `backend/Korp.slnx`, configure **Multiple startup projects** com os dois projetos como **Start** e execute com **Ctrl+F5**.

### 4. Subir o frontend

```bash
cd frontend
npm install
ng serve
```

### 5. Acessar

| Aplicação | URL |
|---|---|
| **Frontend** | http://localhost:4200 |
| Swagger — Estoque | https://localhost:7261/swagger |
| Swagger — Faturamento | https://localhost:7111/swagger |

---

## Funcionalidades

### Cadastro de produtos

Código, descrição e saldo. O código é único, garantido por índice no banco.

### Cadastro de notas fiscais

Numeração sequencial gerada por *sequence* do PostgreSQL, status inicial **Aberta** e múltiplos produtos com suas quantidades.

Ao criar a nota, o Faturamento consulta o Estoque via HTTP e grava código e descrição do produto no item — um *snapshot* que preserva o dado histórico do documento fiscal.

### Impressão

Ao clicar em **Imprimir**:

1. Exibe indicador de processamento no botão
2. Valida que a nota está **Aberta**
3. Solicita a baixa de estoque ao serviço de Estoque
4. Atualiza o status para **Fechada**

Notas já fechadas têm o botão desabilitado. Se o saldo for insuficiente, a operação é recusada e a nota permanece aberta.

---

## Tratamento de falhas

Se o serviço de Estoque estiver indisponível durante a impressão:

- O Polly executa **retry** com backoff e abre o **circuit breaker** após falhas sucessivas
- A nota **permanece Aberta** e nenhum saldo é alterado
- O usuário recebe a mensagem: *"Serviço de estoque indisponível. A nota permanece aberta e nenhum saldo foi alterado. Tente novamente em instantes."*
- Quando o serviço volta, a operação funciona normalmente

Para reproduzir: encerre o processo do `Estoque.Api` e tente imprimir uma nota aberta.

Todas as respostas de erro seguem o padrão **ProblemDetails** (RFC 7807).

### Idempotência

Como o retry é automático, a baixa de estoque é **idempotente**: o Faturamento envia a identidade da operação no header `Idempotency-Key`, e o Estoque registra as baixas já processadas com índice único. Uma requisição repetida devolve a mesma resposta sem debitar o saldo novamente.

Sem isso, uma resposta perdida na rede faria o retry debitar o estoque duas vezes.

---

## Endpoints

### Estoque — `https://localhost:7261`

| Método | Rota | Descrição |
|---|---|---|
| GET | `/produtos` | Lista os produtos |
| GET | `/produtos/{id}` | Busca um produto |
| POST | `/produtos` | Cadastra um produto |
| PUT | `/produtos/{id}` | Atualiza um produto |
| POST | `/produtos/baixa` | Dá baixa no saldo de um ou mais produtos |

### Faturamento — `https://localhost:7111`

| Método | Rota | Descrição |
|---|---|---|
| GET | `/notas-fiscais` | Lista as notas |
| GET | `/notas-fiscais/{id}` | Busca uma nota |
| POST | `/notas-fiscais` | Cria uma nota |
| POST | `/notas-fiscais/{id}/imprimir` | Imprime a nota, fecha e baixa o estoque |

---

## Estrutura do repositório

```
.
├── docker-compose.yml
├── backend/
│   ├── Korp.slnx
│   ├── Estoque.Api/
│   │   ├── Domain/          entidades
│   │   ├── Data/            DbContext e mapeamentos
│   │   ├── Dtos/            contratos da API
│   │   ├── Endpoints/       endpoints HTTP
│   │   └── Migrations/
│   └── Faturamento.Api/
│       ├── Domain/
│       ├── Data/
│       ├── Dtos/
│       ├── Endpoints/
│       ├── Services/        cliente HTTP do Estoque
│       ├── Handlers/        tratamento global de exceções
│       └── Migrations/
└── frontend/
    └── src/app/
        ├── models/          interfaces
        ├── services/        acesso às APIs
        └── pages/           telas de produtos e notas fiscais
```

---

## Decisões técnicas

**Banco por serviço.** Cada microsserviço é dono exclusivo dos seus dados. Compartilhar a base acoplaria os serviços pelo schema, resultando em um monólito distribuído.

**Baixa de estoque atômica.** A operação usa `ExecuteUpdateAsync` com a condição de saldo no próprio `WHERE`, gerando um único `UPDATE` no banco. Isso elimina a condição de corrida entre verificar e debitar. Múltiplos itens são processados dentro de uma transação.

**Numeração por sequence.** A numeração fiscal usa uma *sequence* do PostgreSQL em vez de `MAX(numero) + 1`, que seria suscetível a concorrência.

**Sem separação em camadas.** O domínio tem poucas entidades e regras; a organização por pastas mantém a responsabilidade clara sem o custo de indireção de uma Clean Architecture.

**Comunicação síncrona.** A escolha por HTTP com resiliência, em vez de mensageria, prioriza simplicidade operacional e clareza de demonstração no escopo deste projeto.
