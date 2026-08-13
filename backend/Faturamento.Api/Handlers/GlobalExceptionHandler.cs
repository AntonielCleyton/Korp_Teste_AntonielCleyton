using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Polly.CircuitBreaker;

namespace Faturamento.Api.Handlers;

public class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) => _logger = logger;

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        _logger.LogError(
            exception,
            "Falha ao processar {Metodo} {Caminho}",
            httpContext.Request.Method,
            httpContext.Request.Path);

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

        httpContext.Response.StatusCode = status;

        await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = status,
            Title = titulo,
            Detail = detalhe,
            Instance = httpContext.Request.Path
        }, cancellationToken);

        return true;
    }
}