# NFS-WATCH – NFS MONITOR (Portal Nacional)

Projeto independente (fora do DCTF). Monitora pasta local de NFS-e e envia para pasta de rede.

Aplicativo desktop que monitora uma pasta local (UPLOAD), detecta arquivos PDF e XML de NFS-e do Portal Nacional, faz o match por chave de acesso e copia os arquivos para a pasta de rede (DOWNLOAD) organizados por cliente, competência e tipo (Entrada/Saída, PDF/XML).

## Requisitos

- Windows com .NET 10.0 (ou superior) ou .NET 8.0 Runtime.
- Acesso de leitura na pasta UPLOAD e de escrita na pasta DOWNLOAD (rede UNC). O DOWNLOAD deve ser o prefixo cadastrado em Clientes (nome_pasta_rede), ex.: `\\192.168.0.9\Clientes\EMPRESA XYZ\FISCAL\2026`.

## Como usar

1. Execute `NfsProcessor.App.exe` (ou use o atalho após publicar).
2. **Pasta UPLOAD:** Clique em "Selecionar" e escolha a pasta local onde os PDF e XML são depositados.
3. **Pasta DOWNLOAD:** Clique em "Selecionar" e escolha o caminho cadastrado em Clientes (nome_pasta_rede), ex.: `\\serv02\CLIENTES\EMPRESA XYZ\FISCAL\2026`. O app cria sob esse path a estrutura `NFS\COMPETENCIA-01...12\PRESTADO ou TOMADO\PDF` e `...\XML`.
4. Clique em **Iniciar** para começar o monitoramento.
5. Ao chegar um PDF ou XML na pasta UPLOAD, o app extrai a chave (e do PDF: CNPJ, Razão Social, Competência). Quando existir par com a mesma chave, copia ambos para o destino e registra no log.
6. Use **Parar** para encerrar o monitoramento.

**Bandeja do sistema (ao lado do relógio):** ao fechar a janela (X), o app continua rodando e o ícone fica na bandeja. Clique duas vezes no ícone para abrir de novo, ou clique com o botão direito para **Abrir** ou **Sair** (encerra o aplicativo).

**Retry em falha de cópia:** se a cópia para a rede falhar, o app tenta de novo após 5 segundos; se falhar novamente, o erro é registrado no log.

A configuração (pastas e URL da API) é salva por usuário em `%LocalAppData%\NfsProcessor\config.json`. Cada usuário do Windows tem suas próprias preferências.

**API DCTF (intranet):** o app consulta a API do sistema DCTF para obter o nome da pasta de rede por CNPJ (`GET /api/clientes/cnpj/{cnpj}`). O padrão é `http://192.168.0.47:3000` (IP da máquina onde o DCTF está rodando). No DCTF o servidor escuta em `0.0.0.0` (porta 3000), então a API fica acessível pela intranet; use o IP da máquina do servidor em vez de localhost quando o NFS-WATCH rodar em outro PC.

## Estrutura de destino

O DOWNLOAD é o prefixo do cliente (cadastrado em Clientes, nome_pasta_rede). O app cria sob esse prefixo:

- `{DOWNLOAD}\NFS\COMPETENCIA-01\PRESTADO\XML` e `{DOWNLOAD}\NFS\COMPETENCIA-01\PRESTADO\PDF` (notas emitidas – saída)
- `{DOWNLOAD}\NFS\COMPETENCIA-01\TOMADO\XML` e `{DOWNLOAD}\NFS\COMPETENCIA-01\TOMADO\PDF` (notas recebidas – entrada)

COMPETENCIA-01 a COMPETENCIA-12 conforme mês da NF. PRESTADO/TOMADO é obtido do XML (tpNF) ou da pasta de origem quando disponível. Após copiar, o arquivo é removido da pasta de UPLOAD.

## Testes manuais

1. Crie uma pasta local de teste para UPLOAD e uma pasta de rede (ou local) para DOWNLOAD.
2. Coloque um PDF e um XML de NFS-e do Portal Nacional com a mesma chave de 44 dígitos na pasta UPLOAD.
3. Inicie o monitoramento e confira no log as mensagens "Processando..." e "OK: ...".
4. Verifique se as subpastas foram criadas e se o PDF foi para `...\PDF` e o XML para `...\XML`.
5. Valide competência 01 a 12 (pastas "COMPETENCIA-01" … "COMPETENCIA-12") e PRESTADO/TOMADO conforme XML (tpNF).
6. Teste com caminho UNC (ex.: `\\192.168.0.9\clientes`) e confira permissões e criação de diretórios.

Se a extração do PDF falhar (layout diferente do esperado), ajuste os padrões em `PdfNfseExtractor.cs` (regex e busca por "Razão Social", "Competência", etc.).

## Publicar como executável

```powershell
.\publish.ps1
```

O executável estará em `./publish/NfsProcessor.App.exe`.

## Gerar instalador (para distribuir a outros usuários)

1. Instale o [Inno Setup 6](https://jrsoftware.org/isdl.php).
2. Execute:
   ```powershell
   .\build-installer.ps1
   ```
3. O instalador será gerado em `./dist/NfsProcessor-Setup.exe`.

**Características do instalador:**
- Instalação por usuário (não requer administrador).
- Cada usuário do Windows tem sua própria instalação e configuração.
- Config em `%LocalAppData%\NfsProcessor\` — pastas e preferências são do usuário logado.
- Acesso à rede usa as credenciais do usuário que está executando.
- "Iniciar com o Windows" é configurável na interface do app.
