using Prometheus;

namespace Encurtai.Api.Services;

/// <summary>Contadores de negócio da aplicação, sem labels de alta cardinalidade.</summary>
public static class AppMetrics
{
    public static readonly Counter LinksCriados = Metrics.CreateCounter(
        "encurtai_links_criados_total", "Total de links curtos criados.");

    public static readonly Counter Redirecionamentos = Metrics.CreateCounter(
        "encurtai_redirecionamentos_total", "Total de redirecionamentos realizados.");

    public static readonly Counter CodigoNaoEncontrado = Metrics.CreateCounter(
        "encurtai_codigo_nao_encontrado_total", "Total de códigos curtos não encontrados.");

    public static readonly Counter UrlsInvalidas = Metrics.CreateCounter(
        "encurtai_urls_invalidas_total", "Total de URLs rejeitadas por formato inválido.");

    public static readonly Counter FalhasGeracao = Metrics.CreateCounter(
        "encurtai_falhas_geracao_total", "Total de falhas ao gerar ou persistir códigos curtos.");
}
