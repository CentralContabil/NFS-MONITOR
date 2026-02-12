using System;
using System.IO;
using NfsProcessor.Core.Models;

namespace NfsProcessor.Core.Services;

/// <summary>
/// Processa PDF e XML individualmente: extrai dados e dispara evento para cópia imediata (sem vínculo de par).
/// </summary>
public class MatchService
{
    private readonly PdfNfseExtractor _pdfExtractor = new();
    private readonly XmlNfseReader _xmlReader = new();

    /// <summary>Disparado quando a extração do PDF falha (argumento = nome do arquivo).</summary>
    public event EventHandler<string>? PdfExtractionFailed;

    /// <summary>Disparado quando a extração do XML falha (argumento = nome do arquivo).</summary>
    public event EventHandler<string>? XmlExtractionFailed;

    /// <summary>Disparado quando o XML foi extraído com sucesso; o app deve copiar o arquivo para o destino.</summary>
    public event EventHandler<(string XmlPath, NfseXmlData Data)>? XmlProcessed;

    /// <summary>Disparado quando o PDF foi extraído com sucesso; o app deve copiar o arquivo para o destino.</summary>
    public event EventHandler<(string PdfPath, NfsePdfData Data, bool IsFromTomadoFolder)>? PdfProcessed;

    /// <summary>
    /// Processa um arquivo PDF: extrai dados e dispara PdfProcessed para cópia imediata.
    /// isFromTomadoFolder: true = pasta NFS - Tomado (Serviços Tomados); extrai CNPJ do escopo TOMADOR DO SERVIÇO.
    /// </summary>
    public void ProcessPdf(string pdfPath, bool isFromTomadoFolder)
    {
        var data = _pdfExtractor.Extract(pdfPath, isFromTomadoFolder);
        if (data == null || !data.IsValid)
        {
            PdfExtractionFailed?.Invoke(this, Path.GetFileName(pdfPath));
            return;
        }
        PdfProcessed?.Invoke(this, (pdfPath, data, isFromTomadoFolder));
    }

    /// <summary>
    /// Processa um arquivo XML: extrai dados e dispara XmlProcessed para cópia imediata.
    /// isFromTomadoFolder: true = pasta NFS - Tomado; false = pasta NFS - Prestado.
    /// </summary>
    public void ProcessXml(string xmlPath, bool isFromTomadoFolder)
    {
        var data = _xmlReader.Read(xmlPath, isFromTomadoFolder);
        if (data == null || !data.IsValid)
        {
            XmlExtractionFailed?.Invoke(this, Path.GetFileName(xmlPath));
            return;
        }
        XmlProcessed?.Invoke(this, (xmlPath, data));
    }
}
