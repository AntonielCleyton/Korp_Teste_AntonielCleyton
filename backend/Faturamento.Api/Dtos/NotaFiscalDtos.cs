namespace Faturamento.Api.Dtos;

public record NotaFiscalItemRequest(int ProdutoId, int Quantidade);

public record NotaFiscalRequest(List<NotaFiscalItemRequest> Itens);

public record NotaFiscalItemResponse(
    int Id,
    int ProdutoId,
    string ProdutoCodigo,
    string ProdutoDescricao,
    int Quantidade);

public record NotaFiscalResponse(
    int Id,
    int Numero,
    string Status,
    DateTime CriadaEm,
    List<NotaFiscalItemResponse> Itens);