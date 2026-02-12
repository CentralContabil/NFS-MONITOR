using System.IO;
using NfsProcessor.Core.Models;
using NfsProcessor.Core.Services;

// Pasta com PDF+XML (ex.: Doc_exemplo); se não passar, usa Doc_exemplo
var pasta = args.Length > 0 ? args[0] : "Doc_exemplo";
var dir = Path.IsPathRooted(pasta) ? pasta : Path.Combine(Environment.CurrentDirectory, pasta);
if (!Directory.Exists(dir))
    dir = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", pasta);
if (!Directory.Exists(dir))
{
    Console.WriteLine("Pasta não encontrada: " + pasta);
    Console.WriteLine("Uso: dotnet run --project NfsProcessor.Validator -- [pasta]");
    Console.WriteLine("Ex.: dotnet run --project NfsProcessor.Validator -- Doc_exemplo");
    return 1;
}

var pdfFiles = Directory.GetFiles(dir, "*.pdf");
var xmlFiles = Directory.GetFiles(dir, "*.xml");
if (pdfFiles.Length == 0 || xmlFiles.Length == 0)
{
    Console.WriteLine("Coloque pelo menos um .pdf e um .xml na pasta: " + Path.GetFullPath(dir));
    return 1;
}

var pdfExtractor = new PdfNfseExtractor();
var xmlReader = new XmlNfseReader();

// Usar primeiro par por chave (ou primeiro PDF + primeiro XML)
var pdfPath = pdfFiles[0];
var xmlPath = xmlFiles[0];
var pdfData = pdfExtractor.Extract(pdfPath);
var xmlData = xmlReader.Read(xmlPath);

if (pdfData == null || !pdfData.IsValid)
{
    Console.WriteLine("[ERRO] Não foi possível extrair dados do PDF: " + Path.GetFileName(pdfPath));
    return 1;
}
if (xmlData == null || !xmlData.IsValid)
{
    Console.WriteLine("[ERRO] Não foi possível extrair dados do XML: " + Path.GetFileName(xmlPath));
    return 1;
}

// Mesma lógica do MatchService: completar RazaoSocial do XML se PDF estiver vazio
var razaoSocial = pdfData.RazaoSocial;
if (string.IsNullOrWhiteSpace(razaoSocial) || string.Equals(razaoSocial, "NFS-e", StringComparison.OrdinalIgnoreCase))
    razaoSocial = xmlData.RazaoSocial ?? string.Empty;
if (string.IsNullOrWhiteSpace(razaoSocial))
    razaoSocial = "SEM_RAZAO_SOCIAL";

var anoFiscal = pdfData.AnoFiscal >= 2000 && pdfData.AnoFiscal <= 2100 ? pdfData.AnoFiscal : pdfData.Ano;
var basePath = @"\\192.168.0.9\clientes";
var pdfDestPath = DestinationPathBuilder.BuildPdfDestinationPath(basePath, razaoSocial, anoFiscal, pdfData.Mes, pdfData.Ano, xmlData.IsEntrada);
var xmlDestPath = DestinationPathBuilder.BuildXmlDestinationPath(basePath, razaoSocial, anoFiscal, pdfData.Mes, pdfData.Ano, xmlData.IsEntrada);

Console.WriteLine("=== Validação da extração ===");
Console.WriteLine("PDF: " + Path.GetFileName(pdfPath));
Console.WriteLine("XML: " + Path.GetFileName(xmlPath));
Console.WriteLine();
Console.WriteLine("Chave (44): " + pdfData.Chave);
Console.WriteLine("Razão Social: " + (string.IsNullOrWhiteSpace(razaoSocial) || razaoSocial == "SEM_RAZAO_SOCIAL" ? "[VAZIO - ERRO]" : razaoSocial));
Console.WriteLine("Ano Fiscal (pasta FISCAL): " + anoFiscal + (anoFiscal == 2025 ? " [ERRO - esperado 2026 da data de emissão]" : ""));
Console.WriteLine("Competência: " + pdfData.Mes.ToString("D2") + "-" + pdfData.Ano);
Console.WriteLine("Entrada (Tomados): " + xmlData.IsEntrada);
Console.WriteLine();
Console.WriteLine("Caminho PDF: " + pdfDestPath);
Console.WriteLine("Caminho XML: " + xmlDestPath);

var ok = !string.IsNullOrWhiteSpace(xmlData.RazaoSocial) || !string.IsNullOrWhiteSpace(pdfData.RazaoSocial);
if (!ok)
    Console.WriteLine();
Console.WriteLine(ok ? "Validação OK." : "AVISO: Razão social não extraída (PDF e XML).");
return (ok && anoFiscal != 2025) ? 0 : 1;
