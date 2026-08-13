namespace Faturamento.Api.Domain;

public class NotaFiscal
{
    public int Id { get; set; }
    public int Numero { get; set; }
    public StatusNotaFiscal Status { get; set; } = StatusNotaFiscal.Aberta;
    public DateTime CriadaEm { get; set; }
    public List<NotaFiscalItem> Itens { get; set; } = [];
}