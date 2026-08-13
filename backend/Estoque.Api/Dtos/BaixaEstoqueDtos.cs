namespace Estoque.Api.Dtos;

public record BaixaEstoqueItemRequest(int ProdutoId, int Quantidade);

public record BaixaEstoqueRequest(List<BaixaEstoqueItemRequest> Itens);