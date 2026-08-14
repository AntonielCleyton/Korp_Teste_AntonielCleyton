# Detalhamento Técnico

**Projeto:** Sistema de Emissão de Notas Fiscais
**Candidato:** Antoniel Cleyton Santos
**Repositório:** Korp_Teste_AntonielCleyton

---

## 1. Visão geral da solução

O sistema foi construído em arquitetura de microsserviços, com dois serviços independentes em C# e um frontend em Angular.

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
     └────────┬─────────┘  HTTP   └─────────┬────────┘
              │                             │
     ┌────────▼─────────┐         ┌─────────▼────────┐
     │  Postgres        │         │  Postgres        │
     │  estoque         │         │  faturamento     │
     └──────────────────┘         └──────────────────┘
```

| Serviço | Responsabilidade | Dados que possui |
|---|---|---|
| **Estoque.Api** | Cadastro de produtos e controle de saldo | `Produtos` |
| **Faturamento.Api** | Emissão, listagem e impressão de notas fiscais | `NotasFiscais`, `NotasFiscaisItens` |

**Cada serviço é dono exclusivo dos seus dados.** O Faturamento não acessa a base do Estoque — toda comunicação é feita por HTTP. Compartilhar a base acoplaria os serviços pelo schema, resultando em um monólito distribuído: a complexidade da rede sem o benefício do desacoplamento.

Como consequência, não existe `JOIN` entre os dois domínios. Ao criar uma nota, o Faturamento consulta o Estoque e **copia** o código e a descrição do produto para dentro do item da nota. Essa duplicação é intencional e tem duas justificativas:

- **Técnica:** a tabela de produtos vive em outro banco; sem a cópia, exibir uma nota exigiria uma chamada HTTP por item.
- **De negócio:** nota fiscal é documento legal. Se o produto for renomeado no futuro, a nota emitida hoje deve continuar exibindo a descrição vigente na data da emissão. O dado copiado é o historicamente correto.

---

## 2. Frameworks utilizados no C#

### ASP.NET Core 10 — Minimal APIs

Os endpoints foram implementados com **Minimal APIs** em vez de Controllers. Para um CRUD, o modelo de Controllers adiciona indireção sem contrapartida: classe herdando de `ControllerBase`, atributos de roteamento e model binding por convenção. As Minimal APIs declaram o endpoint diretamente, resultando em menos código e leitura mais direta.

Os endpoints são agrupados por recurso com `MapGroup` e registrados no `Program.cs` através de métodos de extensão, mantendo o arquivo de inicialização enxuto.

### Entity Framework Core 10 + Npgsql

ORM oficial da plataforma, com o provider `Npgsql.EntityFrameworkCore.PostgreSQL` para PostgreSQL.

O mapeamento foi feito via **Fluent API** (`OnModelCreating`) em vez de Data Annotations, mantendo as entidades de domínio livres de atributos de persistência. As classes de domínio são POCOs — não conhecem o banco.

O schema é versionado por **migrations**, geradas a partir do modelo em C#. Cada migration tem os métodos `Up` e `Down`, permitindo aplicar e reverter alterações. O EF registra as migrations aplicadas na tabela `__EFMigrationsHistory`.

### Microsoft.Extensions.Http.Resilience (Polly v8)

Pacote da Microsoft construído sobre o Polly, aplicado ao `HttpClient` do Faturamento que se comunica com o Estoque. Detalhado na seção 5.

### OpenAPI e Swagger UI

A partir do .NET 9 a Microsoft removeu o Swashbuckle do template padrão, mantendo apenas o gerador nativo de documento OpenAPI, sem interface. A solução adotada usa:

- `Microsoft.AspNetCore.OpenApi` — gerador oficial do documento OpenAPI
- `Swashbuckle.AspNetCore.SwaggerUI` — apenas a interface, apontando para o documento em `/openapi/v1.json`

Optou-se por não instalar o `Swashbuckle.AspNetCore` completo, que traria um segundo gerador de documento duplicando a função do pacote nativo.

---

## 3. Uso de LINQ

LINQ foi utilizado em todas as consultas ao banco, através do Entity Framework Core. O ponto central é que o EF **traduz a expressão LINQ em SQL** — os dados não são carregados para a memória e filtrados depois.

### Projeção no banco

```csharp
var produtos = await db.Produtos
    .OrderBy(p => p.Codigo)
    .Select(p => new ProdutoResponse(p.Id, p.Codigo, p.Descricao, p.Saldo))
    .ToListAsync();
```

O `Select` está dentro da consulta, antes do `ToListAsync()`. O EF gera `SELECT "Id", "Codigo", "Descricao", "Saldo" FROM "Produtos" ORDER BY "Codigo"` e materializa diretamente no DTO. Se a ordem fosse invertida, as entidades completas viriam para a memória e a conversão aconteceria em C#, com alocação desnecessária e rastreamento de mudanças inútil.

### Verificação de existência

```csharp
if (await db.Produtos.AnyAsync(p => p.Codigo == request.Codigo))
    return Results.Problem(title: "Código já cadastrado", ...);
```

Traduzido para `EXISTS`, sem trazer registros.

### Carregamento de relacionamento

```csharp
var nota = await db.NotasFiscais
    .Include(n => n.Itens)
    .FirstOrDefaultAsync(n => n.Id == id, cancellationToken);
```

O `Include` gera o `JOIN` com a tabela de itens (*eager loading*). Sem ele, a coleção viria vazia.

### Consultas somente leitura

```csharp
var notas = await db.NotasFiscais
    .AsNoTracking()
    .Include(n => n.Itens)
    .OrderByDescending(n => n.Numero)
    .ToListAsync();
```

`AsNoTracking()` desliga o rastreamento de mudanças em consultas que apenas leem e serializam, economizando memória e processamento. Consultas cujo resultado será alterado — como a da impressão — deliberadamente **não** o utilizam, pois sem rastreamento o `SaveChangesAsync` não geraria o `UPDATE`.

### Atualização sem carregar a entidade

```csharp
var linhasAfetadas = await db.Produtos
    .Where(p => p.Id == item.ProdutoId && p.Saldo >= item.Quantidade)
    .ExecuteUpdateAsync(
        s => s.SetProperty(p => p.Saldo, p => p.Saldo - item.Quantidade),
        cancellationToken);
```

Gera um único `UPDATE` no banco, sem carregar a entidade. Detalhado na seção 6.

### LINQ sobre coleções em memória

Também foi utilizado LINQ sobre coleções já carregadas, sem tradução para SQL:

```csharp
if (request.Itens.Any(i => i.Quantidade <= 0)) { ... }

if (request.Itens.GroupBy(i => i.ProdutoId).Any(g => g.Count() > 1)) { ... }
```

---

## 4. Tratamento de erros e exceções no backend

O tratamento foi organizado em três camadas, e todas as respostas de erro seguem o padrão **ProblemDetails (RFC 7807)** — o que dá ao frontend um único formato para tratar em toda a superfície da API.

### Camada 1 — Validação de entrada

Cada endpoint valida o request antes de qualquer operação e retorna **400** com `Results.ValidationProblem`, que produz um ProblemDetails com o dicionário de erros por campo.

```csharp
var erros = Validar(request);
if (erros.Count > 0)
    return Results.ValidationProblem(erros);
```

### Camada 2 — Erros de negócio

Situações previstas retornam status HTTP específicos com `Results.Problem`:

| Situação | Status |
|---|---|
| Recurso inexistente | **404** Not Found |
| Código de produto duplicado | **409** Conflict |
| Nota com status diferente de Aberta | **409** Conflict |
| Saldo insuficiente para a baixa | **409** Conflict |

```csharp
if (nota.Status != StatusNotaFiscal.Aberta)
    return Results.Problem(
        title: "Nota não está aberta",
        detail: $"A nota {nota.Numero} está com status '{nota.Status}'. Apenas notas abertas podem ser impressas.",
        statusCode: StatusCodes.Status409Conflict);
```

### Camada 3 — Exceções não previstas

Um `IExceptionHandler` global — forma moderna de tratamento no ASP.NET Core, que substitui o middleware `try/catch` manual — captura tudo que escapa dos endpoints:

```csharp
var (status, titulo, detalhe) = exception switch
{
    HttpRequestException or BrokenCircuitException or TimeoutException or TaskCanceledException => (
        StatusCodes.Status503ServiceUnavailable,
        "Serviço de estoque indisponível",
        "Não foi possível comunicar com o serviço de estoque. A nota permanece aberta e nenhum saldo foi alterado. Tente novamente em instantes."),

    _ => (
        StatusCodes.Status500InternalServerError,
        "Erro interno",
        "Ocorreu um erro inesperado ao processar a requisição.")
};
```

O handler distingue **falhas de comunicação** — que viram **503** com mensagem explicativa — de **erros inesperados**, que viram **500** genérico, sem vazar stack trace ao cliente. Toda exceção é registrada em log com o método e o caminho da requisição.

A mensagem de 503 foi redigida para informar três coisas ao usuário: o que ocorreu, o estado do sistema após a falha e o que fazer em seguida.

### Separação entre erro de negócio e falha de infraestrutura

O cliente HTTP do Estoque distingue explicitamente os dois casos:

```csharp
if (resposta.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.NotFound)
{
    var problema = await resposta.Content.ReadFromJsonAsync<ProblemDetails>(...);
    return new ResultadoBaixa(false, problema?.Detail ?? "Não foi possível dar baixa no estoque.");
}

resposta.EnsureSuccessStatusCode();
```

Saldo insuficiente é uma resposta legítima — o serviço funcionou e recusou a operação — e é tratada pelo endpoint. Já uma falha de rede ou um 500 sobe como exceção para o handler global. São situações distintas e recebem tratamentos distintos.

---

## 5. Tratamento de falhas entre microsserviços

### Cliente HTTP tipado

A comunicação usa um *typed client* registrado via `AddHttpClient`, que injeta um `HttpClient` gerenciado pelo `IHttpClientFactory`. Isso evita o problema conhecido de esgotamento de sockets causado pela instanciação manual de `HttpClient`.

O endereço do serviço vem de configuração, nunca do código:

```csharp
client.BaseAddress = new Uri(builder.Configuration["Servicos:EstoqueApi"]!);
```

O código de domínio depende da interface `IEstoqueClient`, não do `HttpClient` — inversão de dependência que isola a regra de negócio do mecanismo de transporte.

### Estratégias de resiliência

```csharp
.AddStandardResilienceHandler(options =>
{
    options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(5);
    options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(20);
    options.Retry.MaxRetryAttempts = 2;
    options.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(15);
});
```

| Estratégia | Configuração | Função |
|---|---|---|
| Timeout por tentativa | 5s | Aborta uma tentativa travada |
| Retry | 2 tentativas adicionais | Recupera falhas transitórias |
| Circuit breaker | janela de 15s | Interrompe as tentativas quando o serviço está claramente indisponível |
| Timeout total | 20s | Limite da operação completa, incluindo os retries |
| Rate limiter | padrão | Limita requisições concorrentes |

O **circuit breaker** é o mecanismo de recuperação automática: após uma proporção de falhas na janela de observação, o circuito abre e as chamadas seguintes falham imediatamente, sem consumir rede nem fazer o usuário aguardar o timeout. Decorrido o intervalo, uma requisição de teste é liberada; havendo sucesso, o circuito fecha e a operação volta ao normal.

### Consistência em caso de falha

A ordem das operações na impressão é deliberada:

1. Carrega a nota e valida que o status é **Aberta**
2. Solicita a baixa ao Estoque
3. Somente após o sucesso da baixa, altera o status para **Fechada**

Se o passo 2 falhar, **a nota permanece Aberta e nenhum saldo é alterado**, deixando o sistema em estado consistente e a operação disponível para nova tentativa. Fechar a nota antes da baixa produziria uma inconsistência permanente.

### Cenário demonstrado

Com o `Estoque.Api` encerrado, a tentativa de impressão exibe o indicador de processamento durante os retries e, ao final, apresenta ao usuário a mensagem de indisponibilidade. A nota permanece Aberta. Restabelecido o serviço, a mesma nota é impressa normalmente.

---

## 6. Tratamento de concorrência

*(Requisito opcional — implementado na baixa de estoque e na numeração das notas.)*

### Baixa de estoque

A implementação ingênua teria uma condição de corrida:

```csharp
var produto = await db.Produtos.FindAsync(id);
if (produto.Saldo < quantidade) return erro;   // janela de tempo
produto.Saldo -= quantidade;
await db.SaveChangesAsync();
```

Entre a verificação e a gravação existe uma janela. Com saldo 1 e duas requisições simultâneas solicitando 1 unidade cada, ambas passariam pela validação e o saldo terminaria negativo.

A implementação adotada faz a verificação e a alteração **no mesmo comando**:

```csharp
.Where(p => p.Id == item.ProdutoId && p.Saldo >= item.Quantidade)
.ExecuteUpdateAsync(s => s.SetProperty(p => p.Saldo, p => p.Saldo - item.Quantidade))
```

Traduzido para:

```sql
UPDATE "Produtos" SET "Saldo" = "Saldo" - 2
WHERE "Id" = 1 AND "Saldo" >= 2;
```

O PostgreSQL executa o comando atomicamente e trava a linha durante a operação. Requisições concorrentes são serializadas pelo banco: a primeira debita; a segunda reavalia a condição com o saldo já atualizado e não afeta nenhuma linha. O retorno `linhasAfetadas == 0` indica produto inexistente ou saldo insuficiente, casos distinguidos por consulta subsequente.

Como uma nota pode conter vários itens, as baixas ocorrem dentro de uma transação explícita — ou todos os itens são debitados, ou nenhum é.

### Numeração sequencial

A numeração fiscal usa uma **sequence do PostgreSQL**, configurada via Fluent API:

```csharp
modelBuilder.HasSequence<int>("numero_nota_fiscal").StartsAt(1).IncrementsBy(1);

nota.Property(n => n.Numero).HasDefaultValueSql("nextval('numero_nota_fiscal')");
```

A alternativa comum, `SELECT MAX(numero) + 1`, é suscetível à mesma classe de problema: duas requisições simultâneas leem o mesmo valor máximo e geram números duplicados. Uma sequence é atômica por natureza — o banco garante que dois `nextval` jamais retornem o mesmo valor.

---

## 6.1. Idempotência

*(Requisito opcional — implementado na baixa de estoque.)*

### O problema que ela resolve

A implementação de resiliência descrita na seção 5 cria um risco: se o Estoque processar a baixa mas a resposta se perder na rede, o retry do Polly reenviará a requisição e **o saldo será debitado duas vezes**. Retry e idempotência são complementares — implementar um sem o outro deixa uma falha aberta.

### A chave

A operação "dar baixa dos itens da nota X" é única por natureza: uma nota só pode ser impressa uma vez. A própria identidade da nota serve como chave, dispensando geração de identificadores ou coordenação entre os serviços.

O Faturamento envia a chave no header `Idempotency-Key`, seguindo a convenção adotada por APIs públicas como Stripe e PayPal:

```csharp
var resultado = await estoque.BaixarEstoqueAsync(itens, $"nota-{nota.Id}", cancellationToken);
```

### O registro

O Estoque mantém a tabela `BaixasProcessadas`, com índice único sobre a chave:

```csharp
modelBuilder.Entity<BaixaProcessada>(baixa =>
{
    baixa.HasKey(b => b.Id);
    baixa.Property(b => b.Chave).IsRequired().HasMaxLength(100);
    baixa.HasIndex(b => b.Chave).IsUnique();
});
```

### O fluxo

```csharp
var jaProcessada = await db.BaixasProcessadas
    .AnyAsync(b => b.Chave == chaveIdempotencia, cancellationToken);

if (jaProcessada)
    return Results.NoContent();

await using var transacao = await db.Database.BeginTransactionAsync(cancellationToken);

// ... baixas de saldo ...

db.BaixasProcessadas.Add(new BaixaProcessada
{
    Chave = chaveIdempotencia,
    ProcessadaEm = DateTime.UtcNow
});

try
{
    await db.SaveChangesAsync(cancellationToken);
    await transacao.CommitAsync(cancellationToken);
}
catch (DbUpdateException)
{
    await transacao.RollbackAsync(cancellationToken);
    return Results.NoContent();
}
```

A proteção opera em duas camadas, mesmo padrão utilizado na validação de código duplicado de produto:

- A consulta `AnyAsync` resolve o caso comum de forma barata, sem abrir transação
- O **índice único** garante a correção sob concorrência: se duas requisições idênticas passarem simultaneamente pela consulta, a segunda falha no `SaveChangesAsync`, a transação é revertida — desfazendo também as baixas de saldo já aplicadas — e a resposta retornada é a mesma da primeira

O registro da chave ocorre **dentro da mesma transação** das baixas. Ou ambos são efetivados, ou nenhum é — não há estado em que o saldo tenha sido debitado sem o registro correspondente.

A resposta é idêntica na primeira execução e nas repetições, que é a definição de idempotência: quem chama não precisa saber se a operação já havia sido processada.

---

## 7. Frontend — Angular

Aplicação criada com Angular CLI 22, utilizando componentes **standalone** e detecção de mudanças **zoneless** (padrão da versão), o que implica o uso de *signals* para o estado dos componentes.

### 7.1 Ciclos de vida utilizados

**`ngOnInit`** — utilizado nos dois componentes de página (`Produtos` e `NotasFiscais`) para disparar o carregamento inicial dos dados.

```typescript
export class Produtos implements OnInit {
  ngOnInit(): void {
    this.carregar();
  }
}
```

A escolha por `ngOnInit` em vez do construtor é deliberada: o construtor destina-se à montagem do objeto e à injeção de dependências, não a efeitos colaterais. No momento em que ele executa, o componente ainda não está totalmente inicializado. A separação também torna o componente instanciável em teste sem disparar requisições HTTP.

**`ngOnDestroy` não foi utilizado**, e essa também é uma decisão consciente. Ele seria necessário para encerrar inscrições em fluxos de longa duração, evitando vazamento de memória. Todas as inscrições da aplicação são sobre Observables do `HttpClient`, que **completam automaticamente** após a resposta e liberam seus recursos. Adicionar `ngOnDestroy` com `takeUntil` aqui seria código sem função.

### 7.2 Uso de RxJS

RxJS é a base do `HttpClient` do Angular: todos os métodos retornam `Observable`. Diferentemente de uma `Promise`, o Observable do `HttpClient` é *cold* — a requisição HTTP só é disparada quando há inscrição via `subscribe`.

**Operador `finalize`** — utilizado em todas as operações que exibem indicador de carregamento:

```typescript
this.notaService.imprimir(nota.id)
  .pipe(finalize(() => this.imprimindoId.set(null)))
  .subscribe({
    next: (atualizada) => { ... },
    error: (erro) => this.avisar(mensagemDeErro(erro))
  });
```

O `finalize` executa quando o Observable termina, independentemente de sucesso ou erro — é o equivalente ao `finally` de um `try/catch`. Sem ele, desligar o indicador apenas no callback de sucesso deixaria o spinner girando indefinidamente em caso de falha, travando a interface. É exatamente o cenário do teste de indisponibilidade do serviço de estoque.

**`subscribe` com callbacks separados de `next` e `error`** — as duas trilhas são tratadas distintamente: o sucesso atualiza o estado e recarrega as listas; o erro é traduzido em mensagem para o usuário.

### 7.3 Bibliotecas de componentes visuais

**Angular Material** — biblioteca oficial mantida pela equipe do Angular, com tema Material 3. Componentes utilizados:

| Componente | Uso |
|---|---|
| `MatToolbar` | Barra de navegação |
| `MatCard` | Agrupamento das seções de formulário e listagem |
| `MatTable` | Listagem de produtos e de notas fiscais |
| `MatFormField` / `MatInput` | Campos de texto e numéricos |
| `MatSelect` | Seleção de produto na composição da nota |
| `MatButton` | Ações |
| `MatProgressSpinner` | Indicador de processamento na impressão e nos carregamentos |
| `MatSnackBar` | Mensagens de sucesso e de erro |

A escolha pelo Material considerou que ele já fornece todos os componentes necessários às três telas, integra-se ao sistema de temas e mantém consistência visual sem CSS customizado extenso.

### 7.4 Demais bibliotecas do frontend

| Biblioteca | Finalidade |
|---|---|
| `@angular/forms` | Formulários reativos com validação. `FormArray` é utilizado na composição de notas com múltiplos itens |
| `@angular/router` | Roteamento entre as telas de produtos e notas fiscais |
| `@angular/common/http` | Comunicação com as APIs |
| `rxjs` | Programação reativa, conforme seção 7.2 |

### 7.5 Estado com signals

Como a aplicação é zoneless, o Angular não monitora callbacks assíncronos para detectar mudanças. O estado dos componentes é mantido em *signals*, que notificam o framework quando seu valor é alterado:

```typescript
protected readonly notas = signal<NotaFiscal[]>([]);
protected readonly imprimindoId = signal<number | null>(null);

this.notas.set(notas);
```

### 7.6 Tratamento de erros no frontend

Uma única função traduz qualquer erro da API em mensagem para o usuário, aproveitando o fato de o backend padronizar todas as respostas de erro em ProblemDetails:

```typescript
export function mensagemDeErro(erro: unknown): string {
  if (erro instanceof HttpErrorResponse) {
    if (erro.status === 0) {
      return 'Não foi possível conectar ao servidor. Verifique se os serviços estão no ar.';
    }
    const problema = erro.error;
    if (problema?.errors) { /* erro de validação: primeira mensagem */ }
    if (problema?.detail) return problema.detail;
    if (problema?.title) return problema.title;
  }
  return 'Ocorreu um erro inesperado.';
}
```

O tratamento de `status === 0` cobre o caso em que o navegador não obtém resposta alguma — backend fora do ar — situação em que a mensagem genérica seria inadequada.

---

## 8. Gerenciamento de dependências

### Backend — NuGet

As dependências são declaradas como `PackageReference` no arquivo `.csproj`, que funciona como manifesto. O repositório versiona apenas a declaração, nunca binários; os pacotes são restaurados no build a partir do `nuget.org` e armazenados em cache global na máquina. Dependências transitivas são resolvidas automaticamente — por exemplo, o `Microsoft.EntityFrameworkCore` é utilizado sem declaração explícita, pois vem do provider do Npgsql.

Durante o desenvolvimento, o build emitiu o aviso **NU1903**: o pacote `Microsoft.OpenApi` 2.0.0, dependência transitiva, apresentava a vulnerabilidade **CVE-2026-49451** (severidade alta, CVSS 7.5 — referências circulares de schema podem encerrar o processo). A correção foi feita atualizando o pacote pai `Microsoft.AspNetCore.OpenApi` de 10.0.7 para 10.0.11, que já referencia a versão corrigida. Atualizar o pacote pai é preferível a fixar a dependência transitiva manualmente, pois evita uma referência que precisaria ser mantida à mão.

**Pacotes declarados:**

| Pacote | Versão | Finalidade |
|---|---|---|
| `Microsoft.AspNetCore.OpenApi` | 10.0.11 | Geração do documento OpenAPI |
| `Swashbuckle.AspNetCore.SwaggerUI` | 10.2.3 | Interface Swagger |
| `Npgsql.EntityFrameworkCore.PostgreSQL` | 10.0.3 | Provider do EF Core para PostgreSQL |
| `Microsoft.EntityFrameworkCore.Tools` | 10.0.11 | Ferramentas de migration (apenas desenvolvimento) |
| `Microsoft.Extensions.Http.Resilience` | 10.9.0 | Resiliência nas chamadas HTTP (somente Faturamento) |

### Frontend — npm

Dependências declaradas no `package.json`, com versões exatas fixadas no `package-lock.json` para garantir builds reprodutíveis. O diretório `node_modules` não é versionado.

### Golang

**Não aplicável.** A implementação do backend foi feita integralmente em C# / .NET.

---

## 9. Persistência

PostgreSQL 17, executado em containers Docker orquestrados por Docker Compose. **Um banco por serviço**, em containers separados, reforçando o isolamento dos dados.

Os volumes são nomeados e gerenciados pelo Docker, garantindo que os dados persistam entre reinicializações dos containers.

O schema de cada serviço é criado e versionado por migrations do EF Core, o que permite reconstruir o banco a partir do repositório com um único comando.

---

## 10. Escopo e decisões

### Requisitos obrigatórios — todos atendidos

- [x] Arquitetura de microsserviços com dois serviços independentes
- [x] Tratamento de falhas com recuperação e feedback ao usuário
- [x] Conexão real com banco de dados, com persistência física

### Requisitos opcionais

- [x] **Tratamento de concorrência** — implementado na baixa de estoque e na numeração sequencial (seção 6)
- [x] **Idempotência** — implementada na baixa de estoque (seção 6.1)
- [ ] **Uso de Inteligência Artificial** — não implementado

A idempotência foi implementada por ser complementar ao tratamento de falhas exigido nos requisitos obrigatórios: o mecanismo de retry, sem ela, poderia causar débito duplicado de saldo.

O uso de Inteligência Artificial não foi implementado por decisão de escopo. O prazo de entrega também mede a capacidade de priorizar, e optou-se por concentrar o esforço nos aspectos de correção e consistência do sistema, mais aderentes ao domínio de controle de estoque e emissão fiscal.

### Outras decisões

**Sem separação em camadas.** Considerou-se organizar cada serviço em projetos separados de `Domain`, `Application` e `Infrastructure`. A decisão foi por não fazê-lo: o domínio possui poucas entidades e regras, e a indireção adicional não se pagaria. A organização por pastas mantém a responsabilidade clara. Em um domínio com regras de negócio mais complexas, a separação se justificaria.

**Comunicação síncrona.** A alternativa seria mensageria assíncrona com broker e padrão Saga, que ofereceria maior resiliência a indisponibilidades prolongadas. Optou-se por HTTP com resiliência pela simplicidade operacional e pela clareza de demonstração, ciente de que existe uma janela de inconsistência caso a baixa seja efetivada e a gravação do status subsequente falhe.

**Consulta ao Estoque item a item.** Ao criar uma nota, o Faturamento consulta o Estoque uma vez por item. Para o volume deste projeto o custo é irrelevante; a otimização seria um endpoint de consulta em lote aceitando uma lista de identificadores.

**Sem testes automatizados.** Priorizou-se a entrega funcional no prazo. Havendo continuidade, o ponto de partida seriam testes de unidade sobre as regras da baixa de estoque e testes de integração do fluxo de impressão.
