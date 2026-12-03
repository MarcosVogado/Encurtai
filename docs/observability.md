# Observabilidade do Encurtaí

O ambiente Docker Compose inclui métricas HTTP e de negócio na API, métricas de CPU/memória dos contêineres, logs centralizados e um dashboard Grafana provisionado automaticamente.

## Componentes e caminhos

- A API registra métricas HTTP com `prometheus-net.AspNetCore` e as publica em `GET /metrics` na porta interna `8080`.
- O serviço Compose `prometheus` lê `observability/prometheus/prometheus.yml` e coleta `api:8080/metrics` a cada 10 segundos.
- O serviço `blackbox` sonda `/health` e `/health/ready` diretamente na API; assim o Prometheus detecta quando o MongoDB deixa a API sem prontidão, mesmo que `/metrics` continue respondendo.
- Regras em `observability/prometheus/alerts.yml` avaliam disponibilidade, prontidão, erros 5xx, latência p95 e códigos inexistentes. Prometheus não envia notificações sozinho; isso exige configurar Alertmanager.
- O serviço Compose `grafana` provisiona a fonte Prometheus e o dashboard `Encurtaí` ao iniciar.
- O `cadvisor` expõe métricas Prometheus de CPU e memória dos contêineres; Prometheus coleta o endpoint `cadvisor:8080`.
- O Grafana Alloy descobre contêineres pelo Docker Engine e envia seus logs ao Loki. A fonte Loki é provisionada no Grafana; os logs podem ser consultados no painel do dashboard ou em **Explore**.
- A regra exata `location = /metrics` no Nginx responde `404`; Prometheus acessa a API pela rede privada do Compose. A API mantém a porta de diagnóstico do host, configurável por `API_PORT` (padrão `5080`), então `http://localhost:5080/metrics` serve para conferência local. Essa publicação expõe métricas diretamente e deve ser removida/restrita em produção.

## Métricas

O middleware HTTP fornece contagem e duração das requisições, usadas no painel de tráfego por status e no p95. Os contadores de negócio são:

| Métrica | Incrementada quando |
|---|---|
| `encurtai_links_criados_total` | Um link curto é salvo com sucesso. |
| `encurtai_redirecionamentos_total` | Um código é resolvido e a API responde com redirecionamento. |
| `encurtai_codigo_nao_encontrado_total` | Um código não existe e a API responde `404`. |
| `encurtai_urls_invalidas_total` | A validação rejeita a URL e a API responde `400`. |
| `encurtai_falhas_geracao_total` | A geração/persistência não encontra código disponível e a API responde `503`. |

Os contadores não incluem código curto ou URL como labels, evitando séries de alta cardinalidade e exposição desnecessária de dados.

## Dashboard

O dashboard `Encurtaí` é carregado por `observability/grafana/provisioning/dashboards/dashboards.yml` a partir de `observability/grafana/dashboards/encurtai.json`. Ele mostra disponibilidade da API, requisições por status, latência p95, links criados/minuto, redirecionamentos/minuto, erros funcionais/minuto, CPU e memória por contêiner, além dos logs recentes da API, Web, MongoDB e Redis.

Arquivos de provisionamento da fonte e da coleta:

- `observability/grafana/provisioning/datasources/prometheus.yml` aponta para `http://prometheus:9090` e define o UID fixo `prometheus`.
- `observability/prometheus/prometheus.yml` contém o scrape job `encurtai-api`, com `metrics_path: /metrics` e alvo `api:8080`.
- `observability/prometheus/alerts.yml` contém as regras de alerta e o job `encurtai-health` consulta o blackbox exporter.
- `observability/loki/loki-config.yml` configura Loki em modo local, com retenção de 7 dias.
- `observability/alloy/config.alloy` descobre contêineres e encaminha os logs ao Loki.
- cAdvisor exige acesso privilegiado às informações dos contêineres do host. Alloy monta o socket Docker para descoberta e leitura de logs. Essa configuração é destinada ao ambiente local de demonstração; não exponha esses serviços ou permissões em um host compartilhado/produção.

## Executar localmente

1. Na raiz do repositório, crie o `.env` a partir do exemplo e defina a senha do MongoDB:

   ```bash
   cp .env.example .env
   ```

   Configure também `GRAFANA_ADMIN_PASSWORD` com uma senha local própria. As portas configuráveis são `PROMETHEUS_PORT` (padrão `9090`) e `GRAFANA_PORT` (padrão `3000`). Loki não publica porta no host; Grafana o acessa pela rede interna do Compose.
2. Construa e inicie os serviços:

   ```bash
   docker compose up -d --build
   ```
3. Abra o Grafana em <http://localhost:3000> e entre com `GRAFANA_ADMIN_USER`/`GRAFANA_ADMIN_PASSWORD` (padrões do exemplo: `admin`/`admin`). O dashboard aparece na pasta **Encurtai** sem configuração manual. Prometheus pode ser consultado em <http://localhost:9090>.
4. Confira <http://localhost:9090/targets>: `encurtai-api`, `encurtai-health` (duas sondagens), `prometheus` e `cadvisor` devem estar UP. Consulte <http://localhost:9090/alerts> para regras e alertas ativos.
5. Consulte as métricas em `http://localhost:5080/metrics` (API direta) e confirme que `http://localhost:8080/metrics` retorna 404 (Nginx). Gere tráfego usando `POST /api/encurtar`, o link curto retornado, uma URL inválida e um código inexistente de seis caracteres; confira `encurtai_*` e `http_requests_received_total` no Prometheus.
6. Para verificar a prontidão, execute `docker compose stop mongo`, aguarde mais de um minuto e confira `ApiNaoPronta` em `/alerts`; depois execute `docker compose start mongo`.

7. Para exercitar logs e consumo, faça algumas chamadas HTTP (incluindo uma URL inválida e um código inexistente), aguarde alguns segundos e abra o dashboard. O painel **Logs da aplicação e dependências** mostra os registros recentes; **CPU por contêiner** e **Memória em uso por contêiner** mostram API, Web, MongoDB e Redis. Também é possível consultar os logs em **Explore → Loki** com `{container=~".*encurtai-(api|web|mongo|redis).*"}`.

Variáveis novas: `PROMETHEUS_PORT` (padrão `9090`) e, no dashboard existente, `GRAFANA_PORT`, `GRAFANA_ADMIN_USER` e `GRAFANA_ADMIN_PASSWORD`. Prometheus mantém 15 dias de séries no volume `prometheus-data`; Loki mantém logs por 7 dias em `loki-data`.

Validação local de regras: `docker compose exec prometheus promtool check rules /etc/prometheus/alerts.yml`.

Para encerrar sem apagar séries históricas nem dados do MongoDB, execute `docker compose down`. Os dados ficam nos volumes `mongo-data`, `prometheus-data`, `grafana-data`, `loki-data` e `alloy-data`. Para remover todos os volumes e seus dados, execute `docker compose down -v`.

## Arquivos alterados/adicionados

- `src/Encurtai.Api/Program.cs` e `src/Encurtai.Api/Services/AppMetrics.cs`: middleware HTTP, endpoint `/metrics` e contadores de negócio.
- `src/Encurtai.Api/Encurtai.Api.csproj` e `src/Encurtai.Api/packages.lock.json`: pacote e lock de dependências.
- `docker-compose.yml` e `.env.example`: serviços Prometheus, blackbox, cAdvisor, Loki, Alloy e Grafana.
- `observability/prometheus/`, `observability/loki/`, `observability/alloy/` e `observability/grafana/`: coleta, retenção, fontes de dados e dashboard provisionado.
