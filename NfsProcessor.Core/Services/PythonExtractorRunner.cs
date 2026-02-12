using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using NfsProcessor.Core.Models;

namespace NfsProcessor.Core.Services;

/// <summary>
/// Invoca o script Python extract_nfse.py para extrair dados de PDF/XML.
/// Se Python não estiver disponível ou o script falhar, retorna null (fallback para extratores C#).
/// </summary>
public static class PythonExtractorRunner
{
    /// <summary>Pasta onde estão extract_nfse.py e (opcional) o ambiente Python. Definida pela App na inicialização.</summary>
    public static string? ScriptDirectory { get; set; }

    private static string? GetScriptPath()
    {
        var dir = ScriptDirectory;
        if (string.IsNullOrWhiteSpace(dir)) return null;
        var path = Path.Combine(dir, "extract_nfse.py");
        return File.Exists(path) ? path : null;
    }

    private static string? FindPython()
    {
        foreach (var name in new[] { "python", "python3", "py" })
        {
            try
            {
                var si = new ProcessStartInfo
                {
                    FileName = name,
                    Arguments = "--version",
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                using var p = Process.Start(si);
                if (p != null && p.WaitForExit(2000) && p.ExitCode == 0)
                    return name;
            }
            catch
            {
                // ignorar
            }
        }
        return null;
    }

    /// <summary>Tenta extrair dados do PDF via Python. Retorna null se Python indisponível ou falha.</summary>
    public static NfsePdfData? ExtractPdf(string pdfPath)
    {
        var scriptPath = GetScriptPath();
        var python = FindPython();
        if (scriptPath == null || python == null) return null;

        try
        {
            var args = $"\"{scriptPath}\" pdf \"{pdfPath}\"";
            var si = new ProcessStartInfo
            {
                FileName = python,
                Arguments = args,
                WorkingDirectory = ScriptDirectory ?? Path.GetDirectoryName(scriptPath),
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using var p = Process.Start(si);
            if (p == null) return null;
            var stdout = p.StandardOutput.ReadToEnd();
            p.WaitForExit(15000);
            if (p.ExitCode != 0) return null;

            var json = stdout.Trim();
            if (string.IsNullOrEmpty(json) || json == "null") return null;

            var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var chave = root.TryGetProperty("chave", out var c) ? c.GetString() : null;
            if (string.IsNullOrEmpty(chave) || chave!.Length != 44) return null;

            var data = new NfsePdfData
            {
                Chave = chave,
                Cnpj = root.TryGetProperty("cnpj", out var cnpj) ? cnpj.GetString() ?? "" : "",
                RazaoSocial = root.TryGetProperty("razao_social", out var rs) ? rs.GetString() ?? "NFS-e" : "NFS-e",
                Ano = root.TryGetProperty("ano", out var ano) && ano.TryGetInt32(out var a) ? a : 2000,
                Mes = root.TryGetProperty("mes", out var mes) && mes.TryGetInt32(out var m) ? m : 1,
                AnoFiscal = root.TryGetProperty("ano_fiscal", out var af) && af.TryGetInt32(out var afVal) ? afVal : 0
            };
            if (data.Mes < 1 || data.Mes > 12) data.Mes = 1;
            if (data.Ano < 2000 || data.Ano > 2100) data.Ano = DateTime.Now.Year;
            if (data.AnoFiscal < 2000 || data.AnoFiscal > 2100) data.AnoFiscal = data.Ano;
            return data.IsValid ? data : null;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Tenta extrair dados do XML via Python. Retorna null se Python indisponível ou falha.</summary>
    public static NfseXmlData? ExtractXml(string xmlPath)
    {
        var scriptPath = GetScriptPath();
        var python = FindPython();
        if (scriptPath == null || python == null) return null;

        try
        {
            var args = $"\"{scriptPath}\" xml \"{xmlPath}\"";
            var si = new ProcessStartInfo
            {
                FileName = python,
                Arguments = args,
                WorkingDirectory = ScriptDirectory ?? Path.GetDirectoryName(scriptPath),
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using var p = Process.Start(si);
            if (p == null) return null;
            var stdout = p.StandardOutput.ReadToEnd();
            p.WaitForExit(10000);
            if (p.ExitCode != 0) return null;

            var json = stdout.Trim();
            if (string.IsNullOrEmpty(json) || json == "null") return null;

            var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var chave = root.TryGetProperty("chave", out var c) ? c.GetString() : null;
            if (string.IsNullOrEmpty(chave) || chave!.Length != 44) return null;

            var isEntrada = true;
            if (root.TryGetProperty("is_entrada", out var ie))
                isEntrada = ie.ValueKind != JsonValueKind.False;

            var razaoSocial = root.TryGetProperty("razao_social", out var rs) ? rs.GetString()?.Trim() : null;
            if (string.IsNullOrWhiteSpace(razaoSocial) && root.TryGetProperty("razaoSocial", out var rs2))
                razaoSocial = rs2.GetString()?.Trim();

            return new NfseXmlData
            {
                Chave = chave,
                IsEntrada = isEntrada,
                RazaoSocial = !string.IsNullOrWhiteSpace(razaoSocial) && razaoSocial!.Length < 300 ? razaoSocial : string.Empty
            };
        }
        catch
        {
            return null;
        }
    }
}
