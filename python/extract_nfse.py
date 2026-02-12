#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
Extrai chave e dados de PDF ou XML de NFS-e. Saída em JSON na stdout.
Uso: python extract_nfse.py pdf "C:/caminho/arquivo.pdf"
     python extract_nfse.py xml "C:/caminho/arquivo.xml"
"""
import argparse
import json
import os
import re
import sys
from pathlib import Path


def chave_from_filename(path: str) -> str | None:
    """Se o nome do arquivo (sem extensão) for 44 ou 50 dígitos (NFSe), retorna chave de 44 (primeiros 44)."""
    name = Path(path).stem
    digits = "".join(c for c in name if c.isdigit())
    if len(digits) == 44:
        return digits
    if len(digits) == 50:
        return digits[:44]  # NFSe Portal Nacional: Id com 50 dígitos; chave de matching = 44
    return None


def extract_pdf(path: str) -> dict | None:
    """Extrai chave, CNPJ, razão social e competência do PDF. Chave pode vir do nome do arquivo."""
    if not os.path.isfile(path):
        return None

    chave = chave_from_filename(path)
    result = {
        "chave": chave or "",
        "cnpj": "",
        "razao_social": "NFS-e",
        "ano": 0,
        "mes": 0,
        "ano_fiscal": 0,
    }

    # Tenta extrair texto do PDF
    text = ""
    try:
        import pdfplumber
        with pdfplumber.open(path) as pdf:
            text = " ".join(p.get("text") or "" for p in pdf.pages)
    except Exception:
        pass

    # Chave: do nome do arquivo ou do texto (DANFSe pode ter 50 dígitos no corpo; usa primeiros 44)
    if chave:
        result["chave"] = chave
    else:
        m = re.search(r"\b(\d{44})\b", text)
        if m:
            result["chave"] = m.group(1)
        else:
            m50 = re.search(r"\b(\d{50})\b", text)
            if m50:
                result["chave"] = m50.group(1)[:44]
            else:
                digits = "".join(c for c in text if c.isdigit())
                for i in range(len(digits) - 43):
                    seg = digits[i : i + 44]
                    if seg.startswith(("35", "32")):
                        result["chave"] = seg
                        break
        if len(result["chave"]) != 44:
            return None

    # CNPJ
    cnpj_m = re.search(r"(\d{2}\.?\d{3}\.?\d{3}/?\d{4}-?\d{2})", text)
    if cnpj_m:
        result["cnpj"] = "".join(c for c in cnpj_m.group(1) if c.isdigit())

    # Data de emissão → ano_fiscal (pasta FISCAL, ex.: 2026)
    emissao_m = re.search(r"(?:Data\s+e\s+Hora\s+da\s+emissão|emissão\s+da\s+NFS-e)[\s\S]*?(\d{1,2})/(\d{1,2})/(\d{4})", text, re.I)
    if emissao_m:
        try:
            y = int(emissao_m.group(3), 10)
            if 2000 <= y <= 2100:
                result["ano_fiscal"] = y
        except ValueError:
            pass

    # Competência no texto: priorizar DD/MM/YYYY (Competência ou Competencia: 31/12/2025)
    comp_m = re.search(r"Compet[eê]ncia[\s\S]*?(\d{1,2})/(\d{1,2})/(\d{4})", text, re.I)
    if not comp_m:
        comp_m = re.search(r"Competencia[\s\S]*?(\d{1,2})/(\d{1,2})/(\d{4})", text, re.I)
    if comp_m:
        try:
            result["mes"] = int(comp_m.group(2), 10)
            result["ano"] = int(comp_m.group(3), 10)
        except ValueError:
            pass
    if not comp_m or result["mes"] < 1 or result["mes"] > 12:
        comp_m = re.search(r"Compet[eê]ncia\s*[:\s]*(\d{1,2})[/\-](\d{4})", text, re.I)
        if not comp_m:
            comp_m = re.search(r"\b(\d{1,2})[/\-](\d{4})\b", text)
        if comp_m:
            try:
                result["mes"] = int(comp_m.group(1), 10)
                result["ano"] = int(comp_m.group(2), 10)
            except ValueError:
                pass
    # Fallback: primeira data DD/MM/YYYY com mês/ano válidos (evita 2005 da chave)
    if result["mes"] < 1 or result["ano"] < 2000:
        for m in re.finditer(r"\b(\d{1,2})/(\d{1,2})/(\d{4})\b", text):
            try:
                mm, aa = int(m.group(2), 10), int(m.group(3), 10)
                if 1 <= mm <= 12 and 2000 <= aa <= 2030:
                    result["mes"] = mm
                    result["ano"] = aa
                    break
            except ValueError:
                continue
    # Último recurso: AAMM na chave (posições 2-5)
    if result["mes"] < 1 or result["ano"] < 2000:
        if len(result["chave"]) >= 6:
            aamm = result["chave"][2:6]
            try:
                aa, mm = int(aamm[:2], 10), int(aamm[2:4], 10)
                result["ano"] = 2000 + aa
                result["mes"] = 12 if mm == 0 else mm
            except ValueError:
                pass
    if result["mes"] < 1 or result["mes"] > 12:
        result["mes"] = 1
    if result["ano"] < 2000 or result["ano"] > 2100:
        result["ano"] = 2000
    if result["ano_fiscal"] < 2000:
        result["ano_fiscal"] = result["ano"]

    # Razão Social (DANFSe: "Nome / Nome Empresarial" ou "Razão Social"); valor pode estar na linha seguinte
    for key in ("Nome Empresarial", "Nome / Nome Empresarial", "Razão Social", "Razao Social", "Razão social", "Nome/Razão"):
        idx = text.find(key)
        if idx >= 0:
            after = text[idx + len(key) :].lstrip(": \n\r\t")
            end = after.find("\n")
            if end > 0:
                after = after[:end]
            end = after.upper().find("CNPJ")
            if end > 0:
                after = after[:end].strip()
            if 2 < len(after) < 300 and after.upper() != "NFS-E":
                result["razao_social"] = after.strip()
                break
            # Valor na próxima linha (ex.: DLM SERVICOS LTDA)
            next_nl = text.find("\n", idx)
            if next_nl > 0 and next_nl < len(text) - 1:
                next_ln = text[next_nl + 1 :].lstrip()
                end_ln = next_ln.find("\n")
                if end_ln > 0:
                    next_ln = next_ln[:end_ln]
                next_ln = next_ln.strip()
                if 2 < len(next_ln) < 300 and "CNPJ" not in next_ln.upper() and next_ln.upper() != "NFS-E":
                    result["razao_social"] = next_ln
            break

    return result if result["chave"] else None


def extract_xml(path: str) -> dict | None:
    """Extrai chave e tipo (Entrada/Saída) do XML. Chave pode vir do nome do arquivo."""
    if not os.path.isfile(path):
        return None

    chave = chave_from_filename(path)
    result = {"chave": chave or "", "is_entrada": True}

    try:
        import xml.etree.ElementTree as ET
        tree = ET.parse(path)
        root = tree.getroot()
    except Exception:
        if chave:
            return {"chave": chave, "is_entrada": True}
        return None

    # Chave no XML: NFSe Portal Nacional infNFSe @Id="NFS"+dígitos, ou NFe infNFe @Id / chNFe
    found = None
    for elem in root.iter():
        if elem.tag.endswith("infNFSe") and elem.get("Id"):
            # Id = "NFS32050022241496504000121..." -> extrair dígitos; usar últimos 44 se > 44
            raw = "".join(c for c in elem.get("Id", "") if c.isdigit())
            if len(raw) >= 44:
                result["chave"] = raw[:44] if len(raw) > 44 else raw
                found = result["chave"]
            break
    if not found:
        for elem in root.iter():
            if elem.tag.endswith("infNFe") and elem.get("Id"):
                raw = "".join(c for c in elem.get("Id", "").replace("NFe", "") if c.isdigit())
                if len(raw) >= 44:
                    found = raw[:44] if len(raw) > 44 else raw
                break
    if not found:
        for elem in root.iter():
            if elem.tag.endswith("chNFe") or elem.tag.endswith("chave"):
                raw = "".join(c for c in (elem.text or "") if c.isdigit())
                if len(raw) >= 44:
                    found = raw[:44] if len(raw) > 44 else raw
                break
    if found and len(found) == 44:
        result["chave"] = found

    # tpEmis: "1" = PRESTADO (saída → Prestados), "2" = TOMADO (entrada → Tomados). Fallback: tpNF (NFe).
    tp_emis = None
    for elem in root.iter():
        if elem.tag.endswith("tpEmis"):
            tp_emis = (elem.text or "").strip()
            break
    if tp_emis == "1":
        result["is_entrada"] = False  # PRESTADO
    elif tp_emis == "2":
        result["is_entrada"] = True   # TOMADO
    else:
        for elem in root.iter():
            if elem.tag.endswith("tpNF"):
                result["is_entrada"] = (elem.text or "").strip() != "1"  # "1" = Saída
                break

    if len(result["chave"]) != 44 and chave:
        return {"chave": chave, "is_entrada": result["is_entrada"]}
    if len(result["chave"]) != 44:
        return None
    return result


def main():
    parser = argparse.ArgumentParser(description="Extrai dados de PDF ou XML NFS-e")
    parser.add_argument("mode", choices=("pdf", "xml"), help="Tipo de arquivo")
    parser.add_argument("path", help="Caminho do arquivo")
    args = parser.parse_args()

    try:
        if args.mode == "pdf":
            out = extract_pdf(args.path)
        else:
            out = extract_xml(args.path)
        print(json.dumps(out, ensure_ascii=False))
    except Exception as e:
        print(json.dumps(None))
        sys.stderr.write(f"Erro: {e}\n")
        sys.exit(1)


if __name__ == "__main__":
    main()
