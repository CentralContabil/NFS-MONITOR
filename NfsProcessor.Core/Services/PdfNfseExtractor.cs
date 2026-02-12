using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NfsProcessor.Core.Models;
using UglyToad.PdfPig;

namespace NfsProcessor.Core.Services;

/// <summary>
/// Extrai CNPJ, Razão Social, Competência e Chave de acesso do texto do PDF da NFS-e.
/// </summary>
public class PdfNfseExtractor
{
    private static readonly Regex CnpjRegex = new(@"(\d{2}\.?\d{3}\.?\d{3}\/?\d{4}-?\d{2})", RegexOptions.Compiled);
    private static readonly Regex Chave44Regex = new(@"\b(\d{44})\b", RegexOptions.Compiled);
    /// <summary>DANFSe: "Chave de Acesso da NFS-e" (campo amarelo) → dado verde = 44 ou 50 dígitos.</summary>
    private static readonly Regex ChaveAcessoNfseRegex = new(@"Chave\s+de\s+Acesso\s+da\s+NFS-e[\s:\-]*(\d{44}|\d{50})", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    /// <summary>DANFSe / NFSe Portal Nacional: chave de 50 dígitos no corpo do PDF; usa os primeiros 44.</summary>
    private static readonly Regex Chave50Regex = new(@"\b(\d{50})\b", RegexOptions.Compiled);
    private static readonly Regex CompetenciaRegex = new(@"Compet[eê]ncia\s*[:\s]*(\d{1,2})[/\-](\d{4})", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    /// <summary>DANFSe: "Competência da NFS-e" (campo) → dado "31/12/2025" → mês=2, ano=3.</summary>
    private static readonly Regex CompetenciaNfseRegex = new(@"Compet[eê]ncia\s+da\s+NFS-e[\s:\-]*(\d{1,2})/(\d{1,2})/(\d{4})", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex CompetenciaDdMmYyyyRegex = new(@"Compet[eê]ncia[\s\S]*?(\d{1,2})/(\d{1,2})/(\d{4})", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    /// <summary>DANFSe: "Data e Hora da emissão da NFS-e" (campo) → ano do dado (apenas o ano para pasta FISCAL).</summary>
    private static readonly Regex EmissaoDdMmYyyyRegex = new(@"(?:Data\s+e\s+Hora\s+da\s+emiss[aã]o\s+(?:da\s+)?NFS[\s\-‐‑‒–—]*e|Data\s+e\s+Hora\s+da\s+emiss[aã]o|emiss[aã]o\s+da\s+NFS[\s\-‐‑‒–—]*e)[\s\S]*?(\d{1,2})/(\d{1,2})/(\d{4})", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    /// <summary>Data com horário (DD/MM/YYYY HH:MM ou HH:MM:SS) — só emissão tem hora; competência é só data.</summary>
    private static readonly Regex EmissaoComHoraRegex = new(@"(\d{1,2})/(\d{1,2})/(\d{4})\s+\d{1,2}[\s:\.]\d{2}(?:[\s:\.]\d{2})?", RegexOptions.Compiled);
    /// <summary>Razão social: captura o valor após "Nome / Nome Empresarial" (mesma linha ou próxima) até CNPJ ou linha vazia.</summary>
    private static readonly Regex NomeEmpresarialRegex = new(@"(?:Nome\s*/\s*Nome\s+Empresarial|Nome\s+Empresarial)\s*:?\s*([\s\S]*?)(?=\s+CNPJ|\n\s*\n|$)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex CompetenciaShortRegex = new(@"\b(\d{1,2})[/\-](\d{4})\b", RegexOptions.Compiled);
    /// <summary>Qualquer data DD/MM/YYYY (fallback para competência).</summary>
    private static readonly Regex QualquerDataDdMmYyyyRegex = new(@"\b(\d{1,2})/(\d{1,2})/(\d{4})\b", RegexOptions.Compiled);

    /// <summary>
    /// Extrai dados do PDF. Prioriza C# (PdfPig + regex do texto) para competência 31/12/2025 → Ano 2025, Mes 12; Python só como fallback.
    /// isFromTomadoFolder: quando true (Serviços Tomados), extrai o CNPJ especificamente do escopo "TOMADOR DO SERVIÇO" (DANFSe: campo amarelo = rótulo, verde = valor).
    /// </summary>
    public NfsePdfData? Extract(string pdfPath, bool isFromTomadoFolder = false)
    {
        if (string.IsNullOrWhiteSpace(pdfPath) || !File.Exists(pdfPath))
            return null;

        var fileNameWithoutExt = Path.GetFileNameWithoutExtension(pdfPath);
        var chaveFromFileName = NormalizeChaveFromFileName(fileNameWithoutExt);

        // 1) Tentar C# primeiro (regex de competência DD/MM/YYYY e emissão evitam ano 2005 da chave)
        try
        {
            using var document = PdfDocument.Open(pdfPath);
            var text = string.Join(" ", document.GetPages().Select(p => p.Text));
            var fromCSharp = ParseExtractedText(text, chaveFromFileName, isFromTomadoFolder);
            if (fromCSharp != null)
                return fromCSharp;
        }
        catch
        {
            // PDF em uso ou inválido
        }

        // 2) Fallback: Python (se disponível)
        var fromPython = PythonExtractorRunner.ExtractPdf(pdfPath);
        if (fromPython != null)
        {
            // Rejeitar resultado Python com ano 2005 + mês 1 (veio da chave, não do texto)
            if (fromPython.Ano == 2005 && fromPython.Mes <= 1 && string.Equals(fromPython.RazaoSocial, "NFS-e", StringComparison.OrdinalIgnoreCase))
            {
                if (chaveFromFileName != null)
                    return BuildFromChaveOnly(chaveFromFileName);
            }
            return fromPython;
        }

        // 3) Só chave do nome do arquivo
        if (chaveFromFileName != null)
            return BuildFromChaveOnly(chaveFromFileName);

        return null;
    }

    /// <summary>Retorna chave de 44 dígitos: nome com 44 dígitos ou primeiros 44 se tiver 50 (NFSe Portal Nacional).</summary>
    private static string? NormalizeChaveFromFileName(string? fileNameWithoutExt)
    {
        if (string.IsNullOrEmpty(fileNameWithoutExt)) return null;
        var digits = new string(fileNameWithoutExt.Where(char.IsDigit).ToArray());
        if (digits.Length == 44) return digits;
        if (digits.Length == 50) return digits.Substring(0, 44);
        return null;
    }

    /// <summary>
    /// Extrai dados do stream do PDF (útil para arquivo ainda em uso). Não usa nome de arquivo.
    /// </summary>
    public NfsePdfData? Extract(Stream pdfStream)
    {
        try
        {
            using var ms = new MemoryStream();
            pdfStream.CopyTo(ms);
            var bytes = ms.ToArray();
            using var document = PdfDocument.Open(bytes);
            var text = string.Join(" ", document.GetPages().Select(p => p.Text));
            return ParseExtractedText(text, null);
        }
        catch
        {
            return null;
        }
    }

    private static NfsePdfData? BuildFromChaveOnly(string chave44)
    {
        var result = new NfsePdfData { Chave = chave44 };
        var now = DateTime.Now.Year;
        if (chave44.Length >= 6)
        {
            var aamm = chave44.Substring(2, 4);
            if (int.TryParse(aamm.Substring(0, 2), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var aa) &&
                int.TryParse(aamm.Substring(2, 2), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var mm))
            {
                result.Ano = 2000 + aa;
                result.Mes = mm == 0 ? 12 : mm;
            }
        }
        if (result.Mes < 1 || result.Mes > 12) result.Mes = DateTime.Now.Month;
        if (result.Ano < 2000 || result.Ano > 2100) result.Ano = now;
        // NFSe: chave pode ter AAMM que gera ano 2005; evitar pasta FISCAL\2005
        if (result.Ano < 2015) result.Ano = now;
        result.AnoFiscal = now;
        result.RazaoSocial = "NFS-e";
        return result.IsValid ? result : null;
    }

    private static NfsePdfData? ParseExtractedText(string text, string? chaveFromFileName = null, bool isFromTomadoFolder = false)
    {
        // Normalizar quebras de linha para facilitar regex (PDF pode vir com \r\n ou \r)
        text = text?.Replace("\r\n", "\n").Replace("\r", "\n") ?? string.Empty;

        var result = new NfsePdfData();

        // Chave: 1) nome do arquivo; 2) campo "Chave de Acesso da NFS-e" (DANFSe); 3) 44/50 dígitos no texto
        if (!string.IsNullOrEmpty(chaveFromFileName))
            result.Chave = chaveFromFileName!;
        else
        {
            var chaveAcessoMatch = ChaveAcessoNfseRegex.Match(text);
            if (chaveAcessoMatch.Success)
            {
                var raw = new string(chaveAcessoMatch.Groups[1].Value.Where(char.IsDigit).ToArray());
                result.Chave = raw.Length == 50 ? raw.Substring(0, 44) : raw;
            }
            if (string.IsNullOrEmpty(result.Chave) || result.Chave.Length != 44)
            {
                var chaveMatch = Chave44Regex.Match(text);
                if (chaveMatch.Success)
                    result.Chave = new string(chaveMatch.Groups[1].Value.Where(char.IsDigit).ToArray());
                else
                {
                    var chave50Match = Chave50Regex.Match(text);
                    if (chave50Match.Success)
                        result.Chave = chave50Match.Groups[1].Value.Substring(0, 44);
                    else
                    {
                        var allDigits = new string(text.Where(char.IsDigit).ToArray());
                        for (int i = 0; i <= allDigits.Length - 44; i++)
                        {
                            var segment = allDigits.Substring(i, 44);
                            if (segment.Length == 44 && (segment.StartsWith("35") || segment.StartsWith("32")))
                            {
                                result.Chave = segment;
                                break;
                            }
                        }
                    }
                }
            }
            if (string.IsNullOrEmpty(result.Chave) || result.Chave.Length != 44)
                return null;
        }

        // CNPJ: extrair do escopo correto conforme pasta (DANFSe: campo amarelo = rótulo, verde = valor)
        // Tomado = TOMADOR DO SERVIÇO; Prestado = EMITENTE / PRESTADOR DO SERVIÇO
        string textForCnpj = text;
        if (isFromTomadoFolder)
        {
            var tomadorMarkers = new[] { "TOMADOR DO SERVIÇO", "Tomador do Serviço", "TOMADOR DO SERVICO", "Tomador do Servico", "TOMADOR" };
            int tomadorIdx = -1;
            foreach (var marker in tomadorMarkers)
            {
                var idx = text.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
                if (idx >= 0 && (tomadorIdx < 0 || idx < tomadorIdx))
                    tomadorIdx = idx;
            }
            if (tomadorIdx >= 0)
            {
                var blockLength = Math.Min(1500, text.Length - tomadorIdx);
                textForCnpj = text.Substring(tomadorIdx, blockLength);
            }
        }
        else
        {
            var prestadorMarkers = new[] { "EMITENTE DA NFS-e", "Emitente da NFS-e", "PRESTADOR DO SERVIÇO", "Prestador do Serviço", "PRESTADOR DO SERVICO", "Prestador do Servico", "EMITENTE", "PRESTADOR" };
            int prestadorIdx = -1;
            foreach (var marker in prestadorMarkers)
            {
                var idx = text.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
                if (idx >= 0 && (prestadorIdx < 0 || idx < prestadorIdx))
                    prestadorIdx = idx;
            }
            if (prestadorIdx >= 0)
            {
                var blockLength = Math.Min(1500, text.Length - prestadorIdx);
                textForCnpj = text.Substring(prestadorIdx, blockLength);
            }
        }
        var cnpjMatch = CnpjRegex.Match(textForCnpj);
        if (cnpjMatch.Success)
            result.Cnpj = new string(cnpjMatch.Groups[1].Value.Where(char.IsDigit).ToArray());

        // Ano Fiscal (pasta FISCAL): só da data de emissão (ex.: 2026). Buscar apenas após o rótulo "Data e Hora da emissão" para não pegar competência (31/12/2025).
        int anoEmissao = 0;
        var idxEmissao = text.IndexOf("Data e Hora da emissão", StringComparison.OrdinalIgnoreCase);
        if (idxEmissao < 0) idxEmissao = text.IndexOf("emissão da NFS", StringComparison.OrdinalIgnoreCase);
        if (idxEmissao < 0) idxEmissao = text.IndexOf("emissao da NFS", StringComparison.OrdinalIgnoreCase);
        var textoEmissao = idxEmissao >= 0 ? text.Substring(idxEmissao, Math.Min(500, text.Length - idxEmissao)) : text;
        var emissaoComHora = EmissaoComHoraRegex.Match(textoEmissao);
        if (emissaoComHora.Success &&
            int.TryParse(emissaoComHora.Groups[3].Value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out anoEmissao) &&
            anoEmissao >= 2000 && anoEmissao <= 2100)
            result.AnoFiscal = anoEmissao;
        else
        {
            var emissaoMatch = EmissaoDdMmYyyyRegex.Match(textoEmissao);
            if (emissaoMatch.Success &&
                int.TryParse(emissaoMatch.Groups[3].Value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out anoEmissao) &&
                anoEmissao >= 2000 && anoEmissao <= 2100)
                result.AnoFiscal = anoEmissao;
        }

        // Competência: extrair do campo "Competência da NFS-e" (DANFSe) → dado 31/12/2025 → Mes=12, Ano=2025
        var compMatch = CompetenciaNfseRegex.Match(text);
        if (!compMatch.Success)
            compMatch = CompetenciaDdMmYyyyRegex.Match(text);
        if (compMatch.Success)
        {
            result.Mes = int.Parse(compMatch.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
            result.Ano = int.Parse(compMatch.Groups[3].Value, System.Globalization.CultureInfo.InvariantCulture);
        }
        else
        {
            compMatch = CompetenciaRegex.Match(text);
            if (!compMatch.Success)
                compMatch = CompetenciaShortRegex.Match(text);
            if (compMatch.Success)
            {
                result.Mes = int.Parse(compMatch.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
                result.Ano = int.Parse(compMatch.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
            }
            else
            {
                // Fallback: primeira data DD/MM/YYYY com mês 1-12 e ano 2000-2030 (evita pegar 2005 da chave)
                foreach (Match m in QualquerDataDdMmYyyyRegex.Matches(text))
                {
                    if (int.TryParse(m.Groups[2].Value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var mm) &&
                        int.TryParse(m.Groups[3].Value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var aa) &&
                        mm >= 1 && mm <= 12 && aa >= 2000 && aa <= 2030)
                    {
                        result.Mes = mm;
                        result.Ano = aa;
                        break;
                    }
                }
            }
        }
        if (result.Mes < 1 || result.Mes > 12 || result.Ano < 2000 || result.Ano > 2100)
        {
            // Último recurso: AAMM na chave (NFSe pode ter formato diferente)
            if (result.Chave?.Length >= 6)
            {
                var aamm = result.Chave.Substring(2, 4);
                if (int.TryParse(aamm.Substring(0, 2), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var aa) &&
                    int.TryParse(aamm.Substring(2, 2), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var mm))
                {
                    result.Ano = 2000 + aa;
                    result.Mes = mm == 0 ? 12 : mm;
                }
            }
        }
        if (result.Mes < 1 || result.Mes > 12) result.Mes = DateTime.Now.Month;
        if (result.Ano < 2000 || result.Ano > 2100) result.Ano = DateTime.Now.Year;
        // NFSe: AAMM na chave pode gerar 2005/01 — evitar pasta FISCAL\2005 e Competência 01-2005
        if (result.Ano < 2015) result.Ano = DateTime.Now.Year;
        if (result.AnoFiscal < 2000) result.AnoFiscal = result.Ano;

        // Razão Social: 1) regex "Nome / Nome Empresarial" : valor; 2) chaves manuais (mesma linha ou próxima)
        var razaoMatch = NomeEmpresarialRegex.Match(text);
        if (razaoMatch.Success)
        {
            var razao = razaoMatch.Groups[1].Value.Trim();
            var firstLine = razao.IndexOf('\n') >= 0 ? razao.Substring(0, razao.IndexOf('\n')).Trim() : razao;
            if (firstLine.Length >= 2 && firstLine.Length < 300 && !string.Equals(firstLine, "NFS-e", StringComparison.OrdinalIgnoreCase) && !firstLine.Contains("CNPJ"))
                result.RazaoSocial = firstLine;
        }
        if (string.IsNullOrWhiteSpace(result.RazaoSocial))
        {
            var razaoKeys = new[] { "Nome / Nome Empresarial", "Nome Empresarial", "Razão Social", "Razao Social", "Razão social", "Nome/Razão" };
            foreach (var key in razaoKeys)
            {
                var idx = text.IndexOf(key, StringComparison.OrdinalIgnoreCase);
                if (idx < 0) continue;
                var after = text.Substring(idx + key.Length).TrimStart(':', ' ', '\n');
                var end = after.IndexOf('\n');
                if (end > 0) after = after.Substring(0, end);
                var cnpjIdx = after.IndexOf("CNPJ", StringComparison.OrdinalIgnoreCase);
                if (cnpjIdx > 0) after = after.Substring(0, cnpjIdx).Trim();
                if (after.Length > 2 && after.Length < 300 && !string.Equals(after, "NFS-e", StringComparison.OrdinalIgnoreCase))
                {
                    result.RazaoSocial = after.Trim();
                    break;
                }
                var nextLineStart = text.IndexOf('\n', idx);
                if (nextLineStart > 0 && nextLineStart < text.Length - 2)
                {
                    var nextLine = text.Substring(nextLineStart + 1).TrimStart();
                    var nextEnd = nextLine.IndexOf('\n');
                    if (nextEnd > 0) nextLine = nextLine.Substring(0, nextEnd);
                    nextLine = nextLine.Trim();
                    if (nextLine.Length > 2 && nextLine.Length < 300 && !nextLine.Contains("CNPJ") && !string.Equals(nextLine, "NFS-e", StringComparison.OrdinalIgnoreCase))
                    {
                        result.RazaoSocial = nextLine;
                        break;
                    }
                }
            }
        }

        return result.IsValid ? result : null;
    }
}
