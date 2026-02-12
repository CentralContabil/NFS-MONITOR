using System;

namespace NfsProcessor.Core.Models;

/// <summary>
/// Argumentos quando um par PDF+XML é encontrado (mesma chave).
/// </summary>
public class MatchedPairEventArgs : EventArgs
{
    public string PdfPath { get; set; } = string.Empty;
    public string XmlPath { get; set; } = string.Empty;
    public NfsePdfData PdfData { get; set; } = null!;
    public bool IsEntrada { get; set; }
}
