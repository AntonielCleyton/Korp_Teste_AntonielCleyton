using Faturamento.Api.Data;
using Faturamento.Api.Domain;
using Faturamento.Api.Dtos;
using Faturamento.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Faturamento.Api.Endpoints;

public static class NotaFiscalEndpoints
{
    public static void MapNotaFiscalEndpoints(this WebApplication app)
    {
        var grupo = app.MapGroup("/notas-fiscais").WithTags("Notas Fiscais");

        grupo.MapGet("/", async (FaturamentoDbContext db) =>
        {
            var notas = await db.NotasFiscais
                .AsNoTracking()
                .Include(n => n.Itens)
                .OrderByDescending(n => n.Numero)
                .ToListAsync();

            return Results.Ok(notas.Select(ParaResponse).ToList());
        });

        grupo.MapGet("/{id:int}", async (int id, FaturamentoDbContext db) =>
        {
            var nota = await db.NotasFiscais
                .AsNoTracking()
                .Include(n => n.Itens)
                .FirstOrDefaultAsync(n => n.Id == id);

            return nota is null
                ? Results.NotFound()
                : Results.Ok(ParaResponse(nota));
        });

        grupo.MapPost("/", async (
            NotaFiscalRequest request,
            FaturamentoDbContext db,
            IEstoqueClient estoque,
            CancellationToken cancellationToken) =>
        {
            var erros = Validar(request);
            if (erros.Count > 0)
                return Results.ValidationProblem(erros);

            var nota = new NotaFiscal
            {
                Status = StatusNotaFiscal.Aberta,
                CriadaEm = DateTime.UtcNow
            };

            foreach (var item in request.Itens)
            {
                var produto = await estoque.ObterProdutoAsync(item.ProdutoId, cancellationToken);

                if (produto is null)
                    return Results.Problem(
                        title: "Produto não encontrado",
                        detail: $"O produto {item.ProdutoId} não existe no estoque.",
                        statusCode: StatusCodes.Status400BadRequest);

                nota.Itens.Add(new NotaFiscalItem
                {
                    ProdutoId = produto.Id,
                    ProdutoCodigo = produto.Codigo,
                    ProdutoDescricao = produto.Descricao,
                    Quantidade = item.Quantidade
                });
            }

            db.NotasFiscais.Add(nota);
            await db.SaveChangesAsync(cancellationToken);

            return Results.Created($"/notas-fiscais/{nota.Id}", ParaResponse(nota));
        });

        grupo.MapPost("/{id:int}/imprimir", async (
            int id,
            FaturamentoDbContext db,
            IEstoqueClient estoque,
            CancellationToken cancellationToken) =>
        {
            var nota = await db.NotasFiscais
                .Include(n => n.Itens)
                .FirstOrDefaultAsync(n => n.Id == id, cancellationToken);

            if (nota is null)
                return Results.NotFound();

            if (nota.Status != StatusNotaFiscal.Aberta)
                return Results.Problem(
                    title: "Nota não está aberta",
                    detail: $"A nota {nota.Numero} está com status '{nota.Status}'. Apenas notas abertas podem ser impressas.",
                    statusCode: StatusCodes.Status409Conflict);

            var itens = nota.Itens.Select(i => new BaixaEstoqueItem(i.ProdutoId, i.Quantidade));

            var resultado = await estoque.BaixarEstoqueAsync(itens, $"nota-{nota.Id}", cancellationToken);

            if (!resultado.Sucesso)
                return Results.Problem(
                    title: "Não foi possível dar baixa no estoque",
                    detail: resultado.Motivo,
                    statusCode: StatusCodes.Status409Conflict);

            nota.Status = StatusNotaFiscal.Fechada;
            await db.SaveChangesAsync(cancellationToken);

            return Results.Ok(ParaResponse(nota));
        });
    }

    private static NotaFiscalResponse ParaResponse(NotaFiscal nota) =>
        new(nota.Id,
            nota.Numero,
            nota.Status.ToString(),
            nota.CriadaEm,
            nota.Itens
                .Select(i => new NotaFiscalItemResponse(
                    i.Id, i.ProdutoId, i.ProdutoCodigo, i.ProdutoDescricao, i.Quantidade))
                .ToList());

    private static Dictionary<string, string[]> Validar(NotaFiscalRequest request)
    {
        var erros = new Dictionary<string, string[]>();

        if (request.Itens is null || request.Itens.Count == 0)
        {
            erros[nameof(request.Itens)] = ["A nota deve ter ao menos um item."];
            return erros;
        }

        if (request.Itens.Any(i => i.Quantidade <= 0))
            erros["Quantidade"] = ["A quantidade de cada item deve ser maior que zero."];

        if (request.Itens.GroupBy(i => i.ProdutoId).Any(g => g.Count() > 1))
            erros["ProdutoId"] = ["Não é permitido repetir o mesmo produto na nota."];

        return erros;
    }
}