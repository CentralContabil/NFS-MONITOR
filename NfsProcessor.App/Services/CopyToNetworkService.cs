using System.IO;
using NfsProcessor.Core.Models;
using NfsProcessor.Core.Services;

namespace NfsProcessor.App.Services;

/// <summary>
/// Cria a árvore de pastas (se não existir) e copia PDF ou XML para a pasta de rede.
/// Regras: não exclui arquivos no destino; não cria pasta cópia; se o caminho já existir, apenas adiciona o novo arquivo.
/// Reporta sucesso ou erro via callback para log.
/// </summary>
public class CopyToNetworkService
{
    /// <summary>(mensagem, isErro)</summary>
    public Action<string, bool>? OnLog { get; set; }

    private const int RetryDelaySeconds = 5;
    private static bool _permissionHintLogged;

    /// <summary>
    /// Copia apenas o XML para o destino. Se a pasta já existir, apenas adiciona o arquivo (não exclui nada no destino).
    /// Remove o arquivo da pasta de UPLOAD após sucesso.
    /// </summary>
    public bool CopyXmlOnly(string downloadBasePath, string xmlPath, NfseXmlData data)
    {
        Log($"[XML] Copiando para rede...", isErro: false);
        EnsureUncConnected(downloadBasePath);
        for (int attempt = 1; attempt <= 2; attempt++)
        {
            try
            {
                var ano = data.Ano >= 2000 && data.Ano <= 2100 ? data.Ano : DateTime.Now.Year;
                var dirXml = DestinationPathBuilder.BuildXmlDestinationPath(
                    downloadBasePath, data.RazaoSocial, ano, data.Mes, ano, data.IsEntrada);
                // Só cria a pasta se não existir; não altera nem exclui nada no destino
                if (!Directory.Exists(dirXml))
                    Directory.CreateDirectory(dirXml);
                var destXml = Path.Combine(dirXml, Path.GetFileName(xmlPath));
                File.Copy(xmlPath, destXml, overwrite: true);
                Log($"[OK] XML salvo → {destXml}", isErro: false);
                TryDeleteFromUpload(xmlPath, "XML");
                return true;
            }
            catch (Exception ex)
            {
                if (attempt == 1) { Log($"[Aviso] Falha na 1ª tentativa. Nova tentativa em {RetryDelaySeconds}s...", isErro: false); Thread.Sleep(RetryDelaySeconds * 1000); }
                else { Log($"[ERRO] Falha ao copiar XML: {ex.Message}", isErro: true); LogPermissionHint(ex); return false; }
            }
        }
        return false;
    }

    /// <summary>
    /// Copia apenas o PDF para o destino. Se a pasta já existir, apenas adiciona o arquivo (não exclui nada no destino).
    /// Remove o arquivo da pasta de UPLOAD após sucesso.
    /// </summary>
    public bool CopyPdfOnly(string downloadBasePath, string pdfPath, NfsePdfData data, bool isEntrada)
    {
        Log($"[PDF] Copiando para rede...", isErro: false);
        EnsureUncConnected(downloadBasePath);
        for (int attempt = 1; attempt <= 2; attempt++)
        {
            try
            {
                var anoFiscal = data.AnoFiscal >= 2000 && data.AnoFiscal <= 2100 ? data.AnoFiscal : data.Ano;
                var dirPdf = DestinationPathBuilder.BuildPdfDestinationPath(
                    downloadBasePath, data.RazaoSocial, anoFiscal, data.Mes, data.Ano, isEntrada);
                // Só cria a pasta se não existir; não altera nem exclui nada no destino
                if (!Directory.Exists(dirPdf))
                    Directory.CreateDirectory(dirPdf);
                var destPdf = Path.Combine(dirPdf, Path.GetFileName(pdfPath));
                File.Copy(pdfPath, destPdf, overwrite: true);
                Log($"[OK] PDF salvo → {destPdf}", isErro: false);
                TryDeleteFromUpload(pdfPath, "PDF");
                return true;
            }
            catch (Exception ex)
            {
                if (attempt == 1) { Log($"[Aviso] Falha na 1ª tentativa. Nova tentativa em {RetryDelaySeconds}s...", isErro: false); Thread.Sleep(RetryDelaySeconds * 1000); }
                else { Log($"[ERRO] Falha ao copiar PDF: {ex.Message}", isErro: true); LogPermissionHint(ex); return false; }
            }
        }
        return false;
    }

    private void EnsureUncConnected(string downloadBasePath)
    {
        var uncRoot = NetworkShareHelper.GetUncRoot(downloadBasePath);
        if (string.IsNullOrEmpty(uncRoot)) return;
        if (NetworkShareHelper.EnsureConnected(uncRoot, null, null))
            Log($"[OK] Conectado à rede: {uncRoot}", isErro: false);
        else
            Log("[Aviso] Conexão com rede pode ter falhado. Tentando com usuário atual...", isErro: false);
    }

    private void LogPermissionHint(Exception ex)
    {
        if (ex.Message?.Contains("denied", StringComparison.OrdinalIgnoreCase) == true && !_permissionHintLogged)
        {
            _permissionHintLogged = true;
            Log("[Aviso] Verifique permissão de gravação na pasta de rede.", isErro: false);
        }
    }

    /// <summary>
    /// Copia o par PDF+XML para a pasta de destino (mantido para compatibilidade; uso preferencial: CopyXmlOnly/CopyPdfOnly).
    /// </summary>
    public bool CopyPair(string downloadBasePath, string pdfPath, string xmlPath, NfsePdfData pdfData, bool isEntrada)
    {
        Log($"[PDF+XML] Copiando arquivos para rede...", isErro: false);

        var uncRoot = NetworkShareHelper.GetUncRoot(downloadBasePath);
        if (!string.IsNullOrEmpty(uncRoot))
        {
            if (NetworkShareHelper.EnsureConnected(uncRoot, null, null))
                Log($"[OK] Conectado à rede: {uncRoot}", isErro: false);
            else
                Log("[Aviso] Conexão com rede pode ter falhado. Tentando com usuário atual...", isErro: false);
        }

        Exception? lastException = null;
        for (int attempt = 1; attempt <= 2; attempt++)
        {
            try
            {
                DoCopy(downloadBasePath, pdfPath, xmlPath, pdfData, isEntrada);
                return true;
            }
            catch (Exception ex)
            {
                lastException = ex;
                if (attempt == 1)
                {
                    Log($"[Aviso] Falha na 1ª tentativa. Nova tentativa em {RetryDelaySeconds}s...", isErro: false);
                    Thread.Sleep(RetryDelaySeconds * 1000);
                }
            }
        }

        Log($"[ERRO] Falha ao copiar par após retry: {lastException?.Message}", isErro: true);
        if (lastException?.Message?.Contains("denied", StringComparison.OrdinalIgnoreCase) == true && !_permissionHintLogged)
        {
            _permissionHintLogged = true;
            Log("Dica: verifique permissão de gravação na pasta de rede. Abra a pasta no Explorer com o mesmo usuário do Windows com que está rodando o app.", isErro: false);
            Log("Se o app foi iniciado como Administrador, tente executar sem \"Executar como administrador\".", isErro: false);
        }
        return false;
    }

    private void DoCopy(string downloadBasePath, string pdfPath, string xmlPath, NfsePdfData pdfData, bool isEntrada)
    {
        // Ano da pasta FISCAL: preferir data de emissão do XML (fonte confiável); fallback para o extraído do PDF
        var anoFiscal = XmlNfseReader.TryGetEmissionYear(xmlPath)
            ?? (pdfData.AnoFiscal >= 2000 && pdfData.AnoFiscal <= 2100 ? pdfData.AnoFiscal : pdfData.Ano);
        var dirPdf = DestinationPathBuilder.BuildPdfDestinationPath(
            downloadBasePath, pdfData.RazaoSocial, anoFiscal, pdfData.Mes, pdfData.Ano, isEntrada);
        var dirXml = DestinationPathBuilder.BuildXmlDestinationPath(
            downloadBasePath, pdfData.RazaoSocial, anoFiscal, pdfData.Mes, pdfData.Ano, isEntrada);

        // Só cria pastas se não existirem; não exclui nem altera nada no destino
        if (!Directory.Exists(dirPdf)) Directory.CreateDirectory(dirPdf);
        if (!Directory.Exists(dirXml)) Directory.CreateDirectory(dirXml);

        var nomePdf = Path.GetFileName(pdfPath);
        var nomeXml = Path.GetFileName(xmlPath);
        var destPdf = Path.Combine(dirPdf, nomePdf);
        var destXml = Path.Combine(dirXml, nomeXml);

        File.Copy(pdfPath, destPdf, overwrite: true);
        File.Copy(xmlPath, destXml, overwrite: true);

        Log($"[OK] PDF salvo → {destPdf}", isErro: false);
        Log($"[OK] XML salvo → {destXml}", isErro: false);

        TryDeleteFromUpload(pdfPath, "PDF");
        TryDeleteFromUpload(xmlPath, "XML");
    }

    private void TryDeleteFromUpload(string filePath, string label)
    {
        try
        {
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
                Log($"[OK] Arquivo removido da pasta de entrada", isErro: false);
            }
        }
        catch (Exception ex)
        {
            Log($"[ERRO] Não foi possível remover {label} da UPLOAD: {ex.Message}", isErro: true);
        }
    }

    private void Log(string message, bool isErro)
    {
        OnLog?.Invoke(message, isErro);
    }
}
