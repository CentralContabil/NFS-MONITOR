using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using NfsProcessor.Core.Models;

namespace NfsProcessor.Core.Services;

/// <summary>
/// Lê chave de acesso e tipo (Entrada/Saída) do XML NFe/NFS-e.
/// </summary>
public class XmlNfseReader
{
    /// <summary>
    /// Extrai o ano da data de emissão do XML (fonte confiável para pasta FISCAL). Retorna null se não encontrar.
    /// </summary>
    public static int? TryGetEmissionYear(string xmlPath)
    {
        if (string.IsNullOrWhiteSpace(xmlPath) || !File.Exists(xmlPath)) return null;
        try
        {
            var doc = XDocument.Load(xmlPath);
            var root = doc.Root;
            if (root == null) return null;
            // Buscar por LocalName (funciona com ou sem namespace; NFSe usa xmlns default)
            var emissionNames = new[] { "dhProc", "dhEmi", "dEmi", "dhEmissao", "dataEmissao", "dEmissao", "dtEmissao", "dhEmissaoNfse", "dataEmissaoNfse" };
            foreach (var name in emissionNames)
            {
                var el = root.Descendants().FirstOrDefault(e => string.Equals(e.Name.LocalName, name, StringComparison.OrdinalIgnoreCase));
                var val = el?.Value?.Trim();
                if (string.IsNullOrWhiteSpace(val)) continue;
                var year = ParseYearFromDate(val!);
                if (year.HasValue) return year;
            }
            foreach (var el in root.Descendants())
            {
                var localName = el.Name.LocalName ?? "";
                if (!localName.Contains("Emiss") && !localName.Contains("emiss")) continue;
                var val = el.Value?.Trim();
                if (string.IsNullOrWhiteSpace(val)) continue;
                var year = ParseYearFromDate(val!);
                if (year.HasValue) return year;
            }
            return null;
        }
        catch { /* falha no parse */ }
        // Fallback: ler arquivo como texto e buscar padrão de data ISO (ex.: 2026-01-16T... ou >2026-01-16<)
        try
        {
            var raw = File.ReadAllText(xmlPath);
            var isoMatch = System.Text.RegularExpressions.Regex.Match(raw, @"(20[2-3][0-9])-\d{2}-\d{2}(?:T|\s|</)");
            if (isoMatch.Success && int.TryParse(isoMatch.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var y) && y >= 2000 && y <= 2100)
                return y;
        }
        catch { }
        return null;
    }

    private static int? ParseYearFromDate(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        value = value.Trim();
        // ISO: 2026-01-16T14:38:43 ou 2026-01-16
        if (value.Length >= 4 && value[0] == '2' && value[1] == '0' && char.IsDigit(value[2]) && char.IsDigit(value[3]))
        {
            if (int.TryParse(value.Substring(0, 4), NumberStyles.None, CultureInfo.InvariantCulture, out var y) && y >= 2000 && y <= 2100)
                return y;
        }
        // DD/MM/YYYY
        var parts = value.Split(new[] { '/', '-', 'T', ' ', ':' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 3 && parts[2].Length == 4 && int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var ano) && ano >= 2000 && ano <= 2100)
            return ano;
        return null;
    }

    /// <summary>Extrai mês e ano da competência/emissão do XML (dCompet YYYY-MM, ou dhEmi/dEmi).</summary>
    private static (int mes, int ano) TryGetCompetenciaMesAno(XDocument doc)
    {
        var root = doc.Root;
        if (root == null) return (1, DateTime.Now.Year);

        // dCompet: formato comum YYYY-MM
        var dCompet = (string?)root.Descendants().FirstOrDefault(e => string.Equals(e.Name.LocalName, "dCompet", StringComparison.OrdinalIgnoreCase))?.Value?.Trim();
        if (!string.IsNullOrWhiteSpace(dCompet))
        {
            var parts = dCompet.Split(new[] { '-', '/', '.' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2 && int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var ano) && ano >= 2000 && ano <= 2100 &&
                int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var mes) && mes >= 1 && mes <= 12)
                return (mes, ano);
            if (parts.Length >= 1 && int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out ano) && ano >= 2000 && ano <= 2100)
                return (1, ano);
        }

        // dhEmi / dEmi: data completa
        foreach (var name in new[] { "dhEmi", "dEmi", "dhProc", "dEmissao", "dataEmissao" })
        {
            var el = root.Descendants().FirstOrDefault(e => string.Equals(e.Name.LocalName, name, StringComparison.OrdinalIgnoreCase));
            var val = el?.Value?.Trim();
            if (string.IsNullOrWhiteSpace(val)) continue;
            // ISO 2026-01-16T...
            if (val.Length >= 7 && val[0] == '2' && val[1] == '0' && val[4] == '-' && int.TryParse(val.Substring(0, 4), NumberStyles.None, CultureInfo.InvariantCulture, out var y) && y >= 2000 && y <= 2100 &&
                int.TryParse(val.Substring(5, 2), NumberStyles.None, CultureInfo.InvariantCulture, out var m) && m >= 1 && m <= 12)
                return (m, y);
        }
        return (1, DateTime.Now.Year);
    }

    /// <summary>
    /// Extrai chave e tipo do XML. Tenta primeiro via Python (se disponível); senão usa lógica C#.
    /// A chave é o nome do arquivo sem extensão quando tiver 44 dígitos.
    /// isFromTomadoFolder: quando informado, define o tipo pela pasta (true = Tomado/razão Tomador, false = Prestado/razão Prestador) em vez de tpEmis/tpNF.
    /// </summary>
    public NfseXmlData? Read(string xmlPath, bool? isFromTomadoFolder = null)
    {
        if (string.IsNullOrWhiteSpace(xmlPath) || !File.Exists(xmlPath))
            return null;

        var fromPython = PythonExtractorRunner.ExtractXml(xmlPath);
        if (fromPython != null)
        {
            try
            {
                var doc = XDocument.Load(xmlPath);
                string tipo;
                if (isFromTomadoFolder.HasValue)
                {
                    tipo = isFromTomadoFolder.Value ? "TOMADO" : "PRESTADO";
                    fromPython.IsEntrada = isFromTomadoFolder.Value;
                }
                else
                {
                    var t = GetTipoFromDocument(doc);
                    tipo = t.tipo;
                    fromPython.IsEntrada = t.isEntrada;
                }
                fromPython.RazaoSocial = ParseRazaoSocialPorTipo(doc, tipo) ?? string.Empty;
                fromPython.Cnpj = ParseCnpjPorTipo(doc, tipo) ?? string.Empty;
                var (mes, ano) = TryGetCompetenciaMesAno(doc);
                fromPython.Mes = mes;
                fromPython.Ano = ano;
            }
            catch { /* mantém chave e IsEntrada do Python; RazaoSocial/Cnpj/Mes/Ano ficam default */ }
            return fromPython;
        }

        var fileNameWithoutExt = Path.GetFileNameWithoutExtension(xmlPath);
        var chaveFromFileName = fileNameWithoutExt != null && fileNameWithoutExt.Length == 44 &&
                               fileNameWithoutExt.All(char.IsDigit)
            ? fileNameWithoutExt
            : null;

        // Se o nome do arquivo é a chave (44 dígitos), já temos resultado garantido
        if (chaveFromFileName != null)
        {
            try
            {
                var doc = XDocument.Load(xmlPath);
                var result = ParseDocument(doc, isFromTomadoFolder);
                if (result != null)
                    return result;
            }
            catch
            {
                // XML inválido ou em uso — usa só o nome do arquivo
            }
            var fallback = new NfseXmlData { Chave = chaveFromFileName, IsEntrada = true };
            if (isFromTomadoFolder.HasValue)
                fallback.IsEntrada = isFromTomadoFolder.Value;
            try
            {
                var doc = XDocument.Load(xmlPath);
                var tipo = isFromTomadoFolder.HasValue ? (isFromTomadoFolder.Value ? "TOMADO" : "PRESTADO") : GetTipoFromDocument(doc).tipo;
                if (isFromTomadoFolder.HasValue)
                    fallback.RazaoSocial = ParseRazaoSocialPorTipo(doc, tipo) ?? string.Empty;
                fallback.Cnpj = ParseCnpjPorTipo(doc, tipo) ?? string.Empty;
                var (mes, ano) = TryGetCompetenciaMesAno(doc);
                fallback.Mes = mes;
                fallback.Ano = ano;
            }
            catch { }
            return fallback;
        }

        try
        {
            var doc = XDocument.Load(xmlPath);
            return ParseDocument(doc, isFromTomadoFolder);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Extrai chave e tipo do stream do XML.
    /// </summary>
    public NfseXmlData? Read(Stream xmlStream)
    {
        try
        {
            var doc = XDocument.Load(xmlStream);
            return ParseDocument(doc);
        }
        catch
        {
            return null;
        }
    }

    private static NfseXmlData? ParseDocument(XDocument doc, bool? isFromTomadoFolder = null)
    {
        var root = doc.Root;
        if (root == null) return null;

        var nsNfe = XNamespace.Get("http://www.portalfiscal.inf.br/nfe");

        // Chave: NFSe Portal Nacional (infNFSe Id="NFS" + dígitos) ou NFe (infNFe Id, chNFe)
        var idVal = (string?)root.Descendants().FirstOrDefault(e => e.Name.LocalName == "infNFSe")?.Attribute("Id")?.Value;
        var chave = !string.IsNullOrWhiteSpace(idVal) ? new string(idVal.Where(char.IsDigit).ToArray()) : null;
        if (chave != null && chave.Length >= 44)
            chave = chave.Length > 44 ? chave.Substring(0, 44) : chave;

        if (string.IsNullOrWhiteSpace(chave) || chave!.Length != 44)
            chave = (string?)root.Descendants(nsNfe + "infNFe").FirstOrDefault()?.Attribute("Id")?.Value
                    ?? (string?)root.Descendants().FirstOrDefault(e => e.Name.LocalName == "infNFe")?.Attribute("Id")?.Value;

        if (!string.IsNullOrWhiteSpace(chave))
            chave = new string(chave.Where(char.IsDigit).ToArray());

        if (string.IsNullOrWhiteSpace(chave) || chave!.Length != 44)
        {
            var chNFe = root.Descendants().FirstOrDefault(e => e.Name.LocalName == "chNFe" || e.Name.LocalName == "chave");
            chave = chNFe?.Value?.Trim();
            if (!string.IsNullOrWhiteSpace(chave))
                chave = new string(chave.Where(char.IsDigit).ToArray());
        }

        if (string.IsNullOrWhiteSpace(chave) || chave!.Length != 44)
            return null;

        var result = new NfseXmlData { Chave = chave };

        string tipo;
        if (isFromTomadoFolder.HasValue)
        {
            tipo = isFromTomadoFolder.Value ? "TOMADO" : "PRESTADO";
            result.IsEntrada = isFromTomadoFolder.Value;
        }
        else
        {
            var (t, isEntrada) = GetTipoFromDocument(doc);
            tipo = t;
            result.IsEntrada = isEntrada;
        }

        result.RazaoSocial = ParseRazaoSocialPorTipo(doc, tipo) ?? string.Empty;
        result.Cnpj = ParseCnpjPorTipo(doc, tipo) ?? string.Empty;
        var (mes, ano) = TryGetCompetenciaMesAno(doc);
        result.Mes = mes;
        result.Ano = ano;

        return result;
    }

    /// <summary>Extrai CNPJ do tomador ou prestador conforme tipo (tag toma/CNPJ ou prest/CNPJ). Retorna 14 dígitos.</summary>
    private static string? ParseCnpjPorTipo(XDocument doc, string tipo)
    {
        var root = doc.Root;
        if (root == null) return null;
        string? raw = null;
        if (string.Equals(tipo, "TOMADO", StringComparison.OrdinalIgnoreCase))
            raw = GetCnpjFromBlock(root, new[] { "toma", "Tomador", "tomador", "IdentificacaoTomador", "TomadorServico" });
        else if (string.Equals(tipo, "PRESTADO", StringComparison.OrdinalIgnoreCase))
            raw = GetCnpjFromBlock(root, new[] { "prest", "prestador", "Prestador", "emit", "PrestadorServico" });
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var digits = new string(raw.Where(char.IsDigit).ToArray());
        return digits.Length == 14 ? digits : null;
    }

    private static string? GetCnpjFromBlock(XElement root, string[] blockNames)
    {
        foreach (var blockName in blockNames)
        {
            var block = root.Descendants().FirstOrDefault(e =>
                string.Equals(e.Name.LocalName, blockName, StringComparison.OrdinalIgnoreCase));
            if (block == null) continue;
            var cnpjEl = block.Descendants().FirstOrDefault(e =>
                string.Equals(e.Name.LocalName, "CNPJ", StringComparison.OrdinalIgnoreCase));
            var val = cnpjEl?.Value?.Trim();
            if (!string.IsNullOrWhiteSpace(val)) return val;
        }
        return null;
    }

    /// <summary>
    /// Lê no XML se é TOMADO ou PRESTADO (tpEmis "2" = Tomado, "1" = Prestado; fallback tpNF). Sempre conferir por chave no XML antes de extrair razão social.
    /// </summary>
    private static (string tipo, bool isEntrada) GetTipoFromDocument(XDocument doc)
    {
        var root = doc.Root;
        if (root == null) return ("INDEFINIDO", true);

        var tpEmis = (string?)root.Descendants().FirstOrDefault(e => e.Name.LocalName == "tpEmis")?.Value?.Trim();
        if (tpEmis == "1") return ("PRESTADO", false);
        if (tpEmis == "2") return ("TOMADO", true);

        var tpNF = (string?)root.Descendants().FirstOrDefault(e => e.Name.LocalName == "tpNF")?.Value?.Trim();
        var isEntrada = tpNF != "1";
        return (isEntrada ? "TOMADO" : "PRESTADO", isEntrada);
    }

    /// <summary>
    /// Condicional para razão social: se TOMADO pega no campo Tomador do Serviço; se PRESTADO pega no Prestador do Serviço; senão NÃO IDENTIFICADO.
    /// </summary>
    private static string? ParseRazaoSocialPorTipo(XDocument doc, string tipo)
    {
        var root = doc.Root;
        if (root == null) return null;

        static bool ValidNome(string? s) =>
            !string.IsNullOrWhiteSpace(s) && s!.Length >= 2 && s.Length < 300 &&
            !string.Equals(s.Trim(), "NFS-e", StringComparison.OrdinalIgnoreCase);

        if (string.Equals(tipo, "TOMADO", StringComparison.OrdinalIgnoreCase))
            return GetRazaoTomador(root, ValidNome) ?? "NÃO IDENTIFICADO";
        if (string.Equals(tipo, "PRESTADO", StringComparison.OrdinalIgnoreCase))
            return GetRazaoPrestador(root, ValidNome) ?? "NÃO IDENTIFICADO";
        return "NÃO IDENTIFICADO";
    }

    private static string? GetRazaoTomador(XElement root, Func<string?, bool> validNome)
    {
        // 1) Elementos que são o bloco do Tomador (depois busca RazaoSocial/Nome/xNome dentro)
        // "toma" = layout comum em NFSe (ex.: BORSOINETTO — xNome dentro de <toma>)
        var tomadorNames = new[] { "toma", "Tomador", "tomador", "IdentificacaoTomador", "TomadorServico", "tomadorServico", "DadosTomador" };
        foreach (var blockName in tomadorNames)
        {
            var tomador = root.Descendants().FirstOrDefault(e =>
                string.Equals(e.Name.LocalName, blockName, StringComparison.OrdinalIgnoreCase));
            if (tomador != null)
            {
                var v = GetRazaoFromElement(tomador, validNome);
                if (v != null) return v;
            }
        }

        // 2) Qualquer RazaoSocial/Nome/xNome que tenha ancestral com nome contendo "Tomador" (layout variados)
        var nomeTags = new[] { "RazaoSocial", "razaoSocial", "xNome", "Nome", "nome", "nomeRazao", "Razao", "NomeEmpresarial" };
        foreach (var tag in nomeTags)
        {
            foreach (var el in root.Descendants().Where(e => string.Equals(e.Name.LocalName, tag, StringComparison.OrdinalIgnoreCase)))
            {
                if (el == null) continue;
                var val = el.Value?.Trim();
                if (!validNome(val)) continue;
                var hasTomadorAncestor = el.Ancestors().Any(a =>
                    (a.Name?.LocalName ?? "").IndexOf("Tomador", StringComparison.OrdinalIgnoreCase) >= 0);
                if (hasTomadorAncestor && val != null) return val;
            }
        }

        return null;
    }

    private static string? GetRazaoFromElement(XElement parent, Func<string?, bool> validNome)
    {
        var names = new[] { "RazaoSocial", "razaoSocial", "xNome", "Nome", "nome", "nomeRazao", "Razao", "NomeEmpresarial" };
        foreach (var name in names)
        {
            var el = parent.Descendants().FirstOrDefault(e => string.Equals(e.Name.LocalName, name, StringComparison.OrdinalIgnoreCase));
            var v = el?.Value?.Trim();
            if (validNome(v)) return v;
        }
        return null;
    }

    private static string? GetRazaoPrestador(XElement root, Func<string?, bool> validNome)
    {
        // NFe: emit/xNome
        var emit = root.Descendants().FirstOrDefault(e => e.Name.LocalName == "emit");
        var xNome = emit?.Elements().FirstOrDefault(e => e.Name.LocalName == "xNome")?.Value?.Trim();
        if (validNome(xNome)) return xNome;

        // NFSe: prest/xNome
        var prest = root.Descendants().FirstOrDefault(e => e.Name.LocalName == "prest");
        var prestNome = prest?.Elements().FirstOrDefault(e => e.Name.LocalName == "xNome")?.Value?.Trim();
        if (validNome(prestNome)) return prestNome;

        // PrestadorServico (ABRASF/Portal)
        var prestadorServico = root.Descendants().FirstOrDefault(e => e.Name.LocalName == "PrestadorServico" || e.Name.LocalName == "prestadorServico");
        if (prestadorServico != null)
        {
            var rs = prestadorServico.Elements().FirstOrDefault(e => e.Name.LocalName == "RazaoSocial" || e.Name.LocalName == "razaoSocial")?.Value?.Trim();
            if (validNome(rs)) return rs;
            var nome = prestadorServico.Elements().FirstOrDefault(e => e.Name.LocalName == "Nome" || e.Name.LocalName == "nome")?.Value?.Trim();
            if (validNome(nome)) return nome;
        }

        // Prestador (outros layouts)
        var prestador = root.Descendants().FirstOrDefault(e => e.Name.LocalName == "Prestador" || e.Name.LocalName == "prestador");
        if (prestador != null)
        {
            var rs = prestador.Elements().FirstOrDefault(e => e.Name.LocalName == "RazaoSocial" || e.Name.LocalName == "razaoSocial")?.Value?.Trim();
            if (validNome(rs)) return rs;
            var nome = prestador.Elements().FirstOrDefault(e => e.Name.LocalName == "Nome" || e.Name.LocalName == "xNome")?.Value?.Trim();
            if (validNome(nome)) return nome;
        }

        return null;
    }
}
