using System.Net;
using Microsoft.AspNetCore.Mvc;

namespace Faturamento.Api.Services;

public record ProdutoEstoque(int Id, string Codigo, string Descricao, int Saldo);

public record BaixaEstoqueItem(int ProdutoId, int Quantidade);

public record BaixaEstoquePayload(List<BaixaEstoqueItem> Itens);

public record ResultadoBaixa(bool Sucesso, string? Motivo);

public interface IEstoqueClient
{
    Task<ProdutoEstoque?> ObterProdutoAsync(
        int produtoId,
        CancellationToken cancellationToken = default);

    Task<ResultadoBaixa> BaixarEstoqueAsync(
        IEnumerable<BaixaEstoqueItem> itens,
        string chaveIdempotencia,
        CancellationToken cancellationToken = default);
}

public class EstoqueClient : IEstoqueClient
{
    private readonly HttpClient _http;

    public EstoqueClient(HttpClient http) => _http = http;

    public async Task<ProdutoEstoque?> ObterProdutoAsync(
        int produtoId,
        CancellationToken cancellationToken = default)
    {
        var resposta = await _http.GetAsync($"/produtos/{produtoId}", cancellationToken);

        if (resposta.StatusCode == HttpStatusCode.NotFound)
            return null;

        resposta.EnsureSuccessStatusCode();

        return await resposta.Content.ReadFromJsonAsync<ProdutoEstoque>(
            cancellationToken: cancellationToken);
    }

    public async Task<ResultadoBaixa> BaixarEstoqueAsync(
        IEnumerable<BaixaEstoqueItem> itens,
        string chaveIdempotencia,
        CancellationToken cancellationToken = default)
    {
        var payload = new BaixaEstoquePayload(itens.ToList());

        var requisicao = new HttpRequestMessage(HttpMethod.Post, "/produtos/baixa")
        {
            Content = JsonContent.Create(payload)
        };

        requisicao.Headers.Add("Idempotency-Key", chaveIdempotencia);

        var resposta = await _http.SendAsync(requisicao, cancellationToken);

        if (resposta.IsSuccessStatusCode)
            return new ResultadoBaixa(true, null);

        if (resposta.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.NotFound)
        {
            var problema = await resposta.Content.ReadFromJsonAsync<ProblemDetails>(
                cancellationToken: cancellationToken);

            return new ResultadoBaixa(false, problema?.Detail ?? "Não foi possível dar baixa no estoque.");
        }

        resposta.EnsureSuccessStatusCode();

        return new ResultadoBaixa(false, null);
    }
}