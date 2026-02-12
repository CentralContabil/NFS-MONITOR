# Extração NFS-e com Python

O NFS-e Processor pode usar este script para extrair dados de PDF e XML quando o Python está instalado, aproveitando bibliotecas como **pdfplumber** para melhor extração de texto.

## Instalação (opcional)

1. Instale o [Python 3](https://www.python.org/downloads/) (3.8 ou superior).
2. Na pasta `python`, crie o ambiente e instale as dependências:

```bash
cd python
pip install -r requirements.txt
```

## Uso pelo aplicativo

O aplicativo C# chama automaticamente o script quando:

- O Python está no `PATH` (`python`, `python3` ou `py`).
- A pasta `python` (com `extract_nfse.py`) está ao lado do executável.

Se o Python não estiver disponível ou o script falhar, o app usa a extração em C# (fallback).

## Teste manual

```bash
python extract_nfse.py pdf "C:\caminho\arquivo.pdf"
python extract_nfse.py xml "C:\caminho\arquivo.xml"
```

A saída é um JSON na stdout (chave, competência, razão social no PDF; chave e tipo no XML).
