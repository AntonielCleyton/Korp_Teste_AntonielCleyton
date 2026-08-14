using Microsoft.AspNetCore.Mvc;
using Estoque.Api.Data;
using Estoque.Api.Domain;
using Estoque.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace Estoque.Api.Endpoints;

public static class ProdutoEndpoints
{
    public static void MapProdutoEndpoints(this WebApplication app)
    {
        var grupo = app.MapGroup("/produtos").WithTags("Produtos");

        grupo.MapGet("/", async (EstoqueDbContext db) =>
        {
            var produtos = await db.Produtos
                .OrderBy(p => p.Codigo)
                .Select(p => new ProdutoResponse(p.Id, p.Codigo, p.Descricao, p.Saldo))
                .ToListAsync();

            return Results.Ok(produtos);
        });

        grupo.MapGet("/{id:int}", async (int id, EstoqueDbContext db) =>
        {
            var produto = await db.Produtos.FindAsync(id);

            return produto is null
                ? Results.NotFound()
                : Results.Ok(new ProdutoResponse(
                    produto.Id, produto.Codigo, produto.Descricao, produto.Saldo));
        });

        grupo.MapPost("/", async (ProdutoRequest request, EstoqueDbContext db) =>
        {
            var erros = Validar(request);
            if (erros.Count > 0)
                return Results.ValidationProblem(erros);

            if (await db.Produtos.AnyAsync(p => p.Codigo == request.Codigo))
                return Results.Problem(
                    title: "Código já cadastrado",
                    detail: $"Já existe um produto com o código '{request.Codigo}'.",
                    statusCode: StatusCodes.Status409Conflict);

            var produto = new Produto
            {
                Codigo = request.Codigo,
                Descricao = request.Descricao,
                Saldo = request.Saldo
            };

            db.Produtos.Add(produto);
            await db.SaveChangesAsync();

            return Results.Created(
                $"/produtos/{produto.Id}",
                new ProdutoResponse(produto.Id, produto.Codigo, produto.Descricao, produto.Saldo));
        });

        grupo.MapPut("/{id:int}", async (int id, ProdutoRequest request, EstoqueDbContext db) =>
        {
            var erros = Validar(request);
            if (erros.Count > 0)
                return Results.ValidationProblem(erros);

            var produto = await db.Produtos.FindAsync(id);
            if (produto is null)
                return Results.NotFound();

            if (await db.Produtos.AnyAsync(p => p.Codigo == request.Codigo && p.Id != id))
                return Results.Problem(
                    title: "Código já cadastrado",
                    detail: $"Já existe outro produto com o código '{request.Codigo}'.",
                    statusCode: StatusCodes.Status409Conflict);

            produto.Codigo = request.Codigo;
            produto.Descricao = request.Descricao;
            produto.Saldo = request.Saldo;

            await db.SaveChangesAsync();

            return Results.NoContent();
        });
        grupo.MapPost("/baixa", async (
            BaixaEstoqueRequest request,
            [FromHeader(Name = "Idempotency-Key")] string? chaveIdempotencia,
            EstoqueDbContext db,
            CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(chaveIdempotencia))
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["Idempotency-Key"] = ["O header Idempotency-Key é obrigatório."]
                });

            if (request.Itens is null || request.Itens.Count == 0)
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["Itens"] = ["Informe ao menos um item para a baixa."]
                });

            var jaProcessada = await db.BaixasProcessadas
                .AnyAsync(b => b.Chave == chaveIdempotencia, cancellationToken);

            if (jaProcessada)
                return Results.NoContent();

            await using var transacao = await db.Database.BeginTransactionAsync(cancellationToken);

            foreach (var item in request.Itens)
            {
                var linhasAfetadas = await db.Produtos
                    .Where(p => p.Id == item.ProdutoId && p.Saldo >= item.Quantidade)
                    .ExecuteUpdateAsync(
                        s => s.SetProperty(p => p.Saldo, p => p.Saldo - item.Quantidade),
                        cancellationToken);

                if (linhasAfetadas == 0)
                {
                    await transacao.RollbackAsync(cancellationToken);

                    var produtoExiste = await db.Produtos
                        .AnyAsync(p => p.Id == item.ProdutoId, cancellationToken);

                    return produtoExiste
                        ? Results.Problem(
                            title: "Saldo insuficiente",
                            detail: $"O produto {item.ProdutoId} não possui saldo suficiente para baixar {item.Quantidade} unidade(s).",
                            statusCode: StatusCodes.Status409Conflict)
                        : Results.Problem(
                            title: "Produto não encontrado",
                            detail: $"O produto {item.ProdutoId} não existe no estoque.",
                            statusCode: StatusCodes.Status404NotFound);
                }
            }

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

            return Results.NoContent();
        });
    }

    private static Dictionary<string, string[]> Validar(ProdutoRequest request)
    {
        var erros = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(request.Codigo))
            erros[nameof(request.Codigo)] = ["O código é obrigatório."];

        if (string.IsNullOrWhiteSpace(request.Descricao))
            erros[nameof(request.Descricao)] = ["A descrição é obrigatória."];

        if (request.Saldo < 0)
            erros[nameof(request.Saldo)] = ["O saldo não pode ser negativo."];

        return erros;
    }
}