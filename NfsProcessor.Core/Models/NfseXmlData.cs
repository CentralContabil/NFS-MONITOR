namespace NfsProcessor.Core.Models;

/// <summary>
/// Dados extraídos do XML da NFe/NFS-e (chave, tipo Entrada/Saída, competência e razão social).
/// </summary>
public class NfseXmlData
{
    /// <summary>Chave de acesso (44 dígitos).</summary>
    public string Chave { get; set; } = string.Empty;

    /// <summary>True = Entrada (Tomado), False = Saída (Prestado).</summary>
    public bool IsEntrada { get; set; } = true;

    /// <summary>Razão social do emitente (emit/xNome ou prest).</summary>
    public string RazaoSocial { get; set; } = string.Empty;

    /// <summary>CNPJ (14 dígitos) do tomador ou prestador conforme pasta de origem.</summary>
    public string Cnpj { get; set; } = string.Empty;

    /// <summary>Mês da competência (1 a 12).</summary>
    public int Mes { get; set; } = 1;

    /// <summary>Ano da competência/emissão (ex.: 2026).</summary>
    public int Ano { get; set; }

    public bool IsValid => !string.IsNullOrWhiteSpace(Chave) && Chave.Length == 44;
}
