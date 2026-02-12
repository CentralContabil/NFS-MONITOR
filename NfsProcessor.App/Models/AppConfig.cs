namespace NfsProcessor.App.Models;

/// <summary>
/// Configuração persistida: pastas de upload (NFS - Tomados e NFS - Prestados), download (rede), tema e opções.
/// </summary>
public class AppConfig
{
    /// <summary>Pasta UPLOAD para NFS-e Tomadas (arquivos que chegam aqui: razão social do Tomador do Serviço).</summary>
    public string UploadPathTomado { get; set; } = string.Empty;

    /// <summary>Pasta UPLOAD para NFS-e Prestadas (arquivos que chegam aqui: razão social do Prestador do Serviço).</summary>
    public string UploadPathPrestado { get; set; } = string.Empty;

    /// <summary>Pasta de destino na rede = prefixo cadastrado em Clientes (nome_pasta_rede). Ex.: \\serv02\CLIENTES\EMPRESA XYZ\FISCAL\2026. O app cria \NFS\COMPETENCIA-01...12\PRESTADO ou TOMADO\PDF e \XML. Usado como fallback quando a API por CNPJ não retorna pasta.</summary>
    public string DownloadPath { get; set; } = @"\\192.168.0.9\Clientes";

    /// <summary>URL base da API DCTF via intranet (ex.: http://192.168.0.47:3000). Se preenchida, o app consulta GET /api/clientes/cnpj/{cnpj} para obter nome_pasta_rede por cliente.</summary>
    public string ApiClientesBaseUrl { get; set; } = "http://192.168.0.47:3000";

    /// <summary>True = tema escuro, False = tema claro.</summary>
    public bool UseDarkTheme { get; set; }

    /// <summary>True = iniciar o aplicativo quando o Windows iniciar. Padrão: ligado.</summary>
    public bool StartWithWindows { get; set; } = true;
}
