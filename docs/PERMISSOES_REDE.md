# Permissões na pasta de rede

Se você consegue **criar pastas manualmente** no Explorer em `\\servidor\clientes\...` mas a automação recebe **Access denied**:

## 1. Executar como o mesmo usuário

- **Não** execute o NFS-e Processor como **Administrador** (botão direito → "Executar como administrador").
- Abra o app com duplo clique; assim ele usa o **mesmo usuário do Windows** que você usa no Explorer e tende a ter as mesmas permissões.

## 2. Credenciais no config.json (opcional)

Se ainda falhar, informe usuário e senha do **usuário que tem permissão na pasta de rede**:

1. Feche o app.
2. Abra o `config.json` (na pasta do executável ou em `publish\`).
3. Inclua (ou edite) as chaves:
   - `NetworkUserName`: usuário do domínio/rede (ex.: `"DOMINIO\\usuario"` ou `"usuario"`).
   - `NetworkPassword`: senha desse usuário.

Exemplo:

```json
{
  "UploadPath": "C:\\Users\\...\\NFS",
  "DownloadPath": "\\\\192.168.0.9\\clientes",
  "UseDarkTheme": true,
  "StartWithWindows": false,
  "NetworkUserName": "seu_usuario",
  "NetworkPassword": "sua_senha"
}
```

O app usa a API do Windows (`WNetAddConnection2`) para **conectar ao share** com essas credenciais antes de criar pastas e copiar arquivos.

## 3. Mapear unidade (alternativa)

No Explorer: **Este computador** → **Mapear unidade de rede** → escolha uma letra (ex.: Z:) e pasta `\\192.168.0.9\clientes`.

No app, em **DOWNLOAD**, use `Z:\` em vez de `\\192.168.0.9\clientes`. O acesso passa a usar a mesma sessão em que você mapeou a unidade.
