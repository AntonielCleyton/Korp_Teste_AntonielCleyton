namespace Estoque.Api.Dtos;

public record ProdutoRequest(string Codigo, string Descricao, int Saldo);

public record ProdutoResponse(int Id, string Codigo, string Descricao, int Saldo);