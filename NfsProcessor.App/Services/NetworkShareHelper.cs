using System.Runtime.InteropServices;

namespace NfsProcessor.App.Services;

/// <summary>
/// Conecta ao share de rede (UNC) com as credenciais do usuário atual ou com usuário/senha informados,
/// para que a automação tenha as mesmas permissões que o Explorer ao criar pastas.
/// </summary>
public static class NetworkShareHelper
{
    private const int RESOURCETYPE_DISK = 0x00000001;
    private const int CONNECT_UPDATE_PROFILE = 0x00000001;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NETRESOURCE
    {
        public int dwScope;
        public int dwType;
        public int dwDisplayType;
        public int dwUsage;
        public string? lpLocalName;
        public string? lpRemoteName;
        public string? lpComment;
        public string? lpProvider;
    }

    [DllImport("mpr.dll", EntryPoint = "WNetAddConnection2W", CharSet = CharSet.Unicode)]
    private static extern int WNetAddConnection2(
        ref NETRESOURCE lpNetResource,
        string? lpPassword,
        string? lpUsername,
        int dwFlags);

    /// <summary>
    /// Extrai a raiz UNC (\\servidor\share) do caminho. Retorna null se não for UNC.
    /// </summary>
    public static string? GetUncRoot(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        var p = path.Trim().Replace('/', '\\');
        if (!p.StartsWith(@"\\", StringComparison.Ordinal)) return null;
        var after = p.Substring(2);
        var next = after.IndexOf('\\');
        if (next <= 0) return p; // \\servidor apenas
        var shareEnd = after.IndexOf('\\', next + 1);
        if (shareEnd < 0) return @"\\" + after; // \\servidor\share
        return @"\\" + after.Substring(0, shareEnd);
    }

    /// <summary>
    /// Conecta ao share UNC para que operações de arquivo/pasta usem as credenciais informadas (ou do usuário atual).
    /// Chamar antes de Directory.CreateDirectory/File.Copy em caminhos de rede.
    /// </summary>
    /// <param name="uncRoot">Raiz do share (ex.: \\192.168.0.9\clientes).</param>
    /// <param name="userName">Usuário do domínio/rede (opcional; null = usa usuário atual).</param>
    /// <param name="password">Senha (opcional; usada apenas se userName for informado).</param>
    /// <returns>True se conectou ou já estava conectado; false em caso de erro.</returns>
    public static bool EnsureConnected(string uncRoot, string? userName, string? password)
    {
        if (string.IsNullOrWhiteSpace(uncRoot)) return false;
        var root = uncRoot.Trim().Replace('/', '\\');
        if (!root.StartsWith(@"\\", StringComparison.Ordinal)) return false;

        var nr = new NETRESOURCE
        {
            dwScope = 0,
            dwType = RESOURCETYPE_DISK,
            dwDisplayType = 0,
            dwUsage = 0,
            lpLocalName = null,
            lpRemoteName = root,
            lpComment = null,
            lpProvider = null
        };

        var useCredentials = !string.IsNullOrWhiteSpace(userName);
        var user = useCredentials ? userName!.Trim() : null;
        var pass = useCredentials ? (password ?? "") : null;

        var result = WNetAddConnection2(ref nr, pass, user, 0);
        return result == 0; // 0 = sucesso; 5 = Access denied, 1326 = usuário/senha inválidos
    }
}
