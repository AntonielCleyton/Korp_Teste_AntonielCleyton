namespace Estoque.Api.Domain;

public class BaixaProcessada
{
    public int Id { get; set; }
    public string Chave { get; set; } = string.Empty;
    public DateTime ProcessadaEm { get; set; }
}