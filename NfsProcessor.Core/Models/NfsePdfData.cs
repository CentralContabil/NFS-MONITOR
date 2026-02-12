namespace NfsProcessor.Core.Models;

/// <summary>
/// Dados extraídos do PDF da NFS-e (Portal Nacional).
/// </summary>
public class NfsePdfData
{
    /// <summary>CNPJ (14 dígitos, apenas números).</summary>
    public string Cnpj { get; set; } = string.Empty;

    /// <summary>Razão Social.</summary>
    public string RazaoSocial { get; set; } = string.Empty;

    /// <summary>Ano da competência (ex.: 2025) — usado na pasta Competência MM-YYYY.</summary>
    public int Ano { get; set; }

    /// <summary>Mês da competência (1 a 12).</summary>
    public int Mes { get; set; }

    /// <summary>Ano fiscal (data de emissão, ex.: 2026) — usado na pasta FISCAL. Se 0, usa Ano.</summary>
    public int AnoFiscal { get; set; }

    /// <summary>Chave de acesso (44 dígitos).</summary>
    public string Chave { get; set; } = string.Empty;

    /// <summary>Indica se os dados mínimos foram extraídos com sucesso.</summary>
    public bool IsValid => !string.IsNullOrWhiteSpace(Chave) && Chave.Length == 44 &&
                           Mes >= 1 && Mes <= 12 && Ano >= 2000 && Ano <= 2100;
}
