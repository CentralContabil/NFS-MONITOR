# Instalador Wizard NFS MONITOR

Instalador completo com assistente gráfico (Próximo / Anterior / Instalar / Concluir).

## Pré-requisito: Inno Setup 6

1. Baixe em: **https://jrsoftware.org/isdl.php**
2. Instale o Inno Setup 6
3. Execute na raiz do projeto: `.\build-installer.ps1`

## O que o instalador inclui

- **Wizard completo**: Bem-vindo, Licença, Pasta, Tarefas, Pronto, Instalação, Concluído
- **Logo e branding**: Banner lateral "NFS MONITOR" + TI CENTRAL CONTABIL
- **Execução como administrador**: Instala em `C:\Program Files\Portal Nacional\NFS MONITOR`
- **Opções**: Atalho na Área de Trabalho, Iniciar com o Windows
- **Paths automáticos**: Se marcar "Criar pasta NFS Tomados" e/ou "NFS Prestados" na Área de Trabalho, o app usa esses caminhos ao iniciar
- **Idioma**: Português (Brasil)

## Logo da empresa na parte inferior

Para exibir a logo da sua empresa no banner (em vez do texto "Portal Nacional"):

1. Coloque o arquivo na **raiz do projeto**: `splash_logo.png`
2. Ou em `installer/`: `logo.png`, `logo.bmp` ou `logo.jpg` (ordem de prioridade)
3. Dimensões sugeridas: até 120×40 px (será redimensionada automaticamente)
4. Execute `.\build-installer.ps1` ou `.\installer\create-wizard-images.ps1`

Se nenhum arquivo for encontrado, o texto "Portal Nacional" será exibido.

## Gerar imagens do wizard

As imagens (WizardImage.bmp, WizardSmallImage.bmp) são geradas automaticamente pelo build.
Para gerar manualmente: `.\installer\create-wizard-images.ps1`

## Saída

`dist\NfsMonitor-Setup.exe` — instalador pronto para distribuição.
