using System.Net.Http;
using System.Text.Json;

namespace NfsProcessor.App.Services;

/// <summary>
/// Consulta a API DCTF (GET /api/clientes/cnpj/{cnpj}) para obter o nome_pasta_rede do cliente.
/// </summary>
public class ClientesApiService
{
    private static readonly HttpClient HttpClient = new()
    {
        Timeout = TimeSpan.FromSeconds(10)
    };

    /// <summary>
    /// Obtém o caminho base da pasta de rede do cliente pelo CNPJ (14 dígitos).
    /// Retorna null se a API não estiver configurada, o cliente não existir ou não tiver nome_pasta_rede.
    /// </summary>
    public async Task<string?> GetPastaRedeByCnpjAsync(string? baseUrl, string cnpj, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(baseUrl))
            return null;

        var cnpjDigits = cnpj == null ? "" : new string(cnpj.Where(char.IsDigit).ToArray());
        if (cnpjDigits.Length != 14)
            return null;

        var url = $"{baseUrl.TrimEnd('/')}/api/clientes/cnpj/{cnpjDigits}";
        try
        {
            var response = await HttpClient.GetAsync(url, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                return null;

            var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (!root.TryGetProperty("success", out var successEl) || !successEl.GetBoolean())
                return null;
            if (!root.TryGetProperty("data", out var dataEl))
                return null;

            // API pode retornar nomePastaRede (camelCase) ou nome_pasta_rede (snake_case)
            if (dataEl.TryGetProperty("nomePastaRede", out var pastaEl))
            {
                var v = pastaEl.GetString()?.Trim();
                if (!string.IsNullOrEmpty(v)) return v;
            }
            if (dataEl.TryGetProperty("nome_pasta_rede", out pastaEl))
            {
                var v = pastaEl.GetString()?.Trim();
                if (!string.IsNullOrEmpty(v)) return v;
            }

            return null;
        }
        catch
        {
            return null;
        }
    }
}
