using System;
using System.IO;
using System.Text;

namespace NfsProcessor.Core.Services;

/// <summary>
/// Monta o caminho de destino na rede.
/// O prefixo base (downloadBasePath) é o cadastrado em Clientes (nome_pasta_rede), ex.:
/// \\serv02\CLIENTES\ACAI BRASIL...\FISCAL\2026
/// O app cria sob esse prefixo: NFS\COMP-MM-AAAA\PRESTADO-XML, PRESTADO-PDF, TOMADO-XML, TOMADO-PDF.
/// Ex.: {base}\NFS\COMP-12-2025\PRESTADO-XML  e  {base}\NFS\COMP-01-2026\TOMADO-PDF
/// </summary>
public static class DestinationPathBuilder
{
    /// <summary>
    /// Sanitiza a razão social para uso como nome de pasta (remove caracteres inválidos).
    /// Se for "NÃO IDENTIFICADO", converte para "NAO_IDENTIFICADO" (ASCII) para evitar problemas em pastas de rede.
    /// </summary>
    public static string SanitizeFolderName(string? razaoSocial)
    {
        if (string.IsNullOrWhiteSpace(razaoSocial))
            return "SEM_RAZAO_SOCIAL";

        var invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder(razaoSocial!.Trim());
        foreach (var c in invalid)
            sb.Replace(c, '_');
        var result = sb.ToString().Trim();
        if (string.Equals(result, "NÃO IDENTIFICADO", StringComparison.OrdinalIgnoreCase))
            return "NAO_IDENTIFICADO";
        return result;
    }

    /// <summary>
    /// Retorna o prefixo base (path cadastrado em Clientes). Não adiciona Razão Social nem FISCAL\Ano.
    /// </summary>
    public static string BuildBaseDestinationPath(
        string downloadBasePath,
        string razaoSocial,
        int anoFiscal,
        int mes,
        int anoCompetencia,
        bool isEntrada)
    {
        return downloadBasePath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    /// <summary>Nome da pasta de competência: COMP-01-2026, COMP-12-2025, etc. (mês e ano).</summary>
    private static string GetCompetenciaFolder(int mes, int anoCompetencia)
    {
        var mesStr = mes.ToString("D2", System.Globalization.CultureInfo.InvariantCulture);
        return $"COMP-{mesStr}-{anoCompetencia}";
    }

    /// <summary>Pasta TOMADO (entrada) ou PRESTADO (saída). isEntrada=true → TOMADO.</summary>
    private static string GetTomadoOuPrestado(bool isEntrada) => isEntrada ? "TOMADO" : "PRESTADO";

    /// <summary>
    /// Caminho completo para a pasta PDF: {base}\NFS\COMP-MM-AAAA\PRESTADO-PDF ou TOMADO-PDF.
    /// </summary>
    public static string BuildPdfDestinationPath(
        string downloadBasePath,
        string razaoSocial,
        int anoFiscal,
        int mes,
        int anoCompetencia,
        bool isEntrada)
    {
        var basePath = BuildBaseDestinationPath(downloadBasePath, razaoSocial, anoFiscal, mes, anoCompetencia, isEntrada);
        var competencia = GetCompetenciaFolder(mes, anoCompetencia);
        var tomadoOuPrestado = GetTomadoOuPrestado(isEntrada);
        return Path.Combine(basePath, "NFS", competencia, $"{tomadoOuPrestado}-PDF");
    }

    /// <summary>
    /// Caminho completo para a pasta XML: {base}\NFS\COMP-MM-AAAA\PRESTADO-XML ou TOMADO-XML.
    /// </summary>
    public static string BuildXmlDestinationPath(
        string downloadBasePath,
        string razaoSocial,
        int anoFiscal,
        int mes,
        int anoCompetencia,
        bool isEntrada)
    {
        var basePath = BuildBaseDestinationPath(downloadBasePath, razaoSocial, anoFiscal, mes, anoCompetencia, isEntrada);
        var competencia = GetCompetenciaFolder(mes, anoCompetencia);
        var tomadoOuPrestado = GetTomadoOuPrestado(isEntrada);
        return Path.Combine(basePath, "NFS", competencia, $"{tomadoOuPrestado}-XML");
    }
}
