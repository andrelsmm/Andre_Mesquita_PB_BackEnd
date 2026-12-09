"""Gera a entrega final consolidada (DOCX) a partir dos textos em docs/entrega/texto.

Uso: python gerar_docx.py <saida.docx>

Os textos usam um Markdown simplificado e algumas diretivas próprias, cada uma em linha própria:
  @incluir ARQUIVO | inicio=PREFIXO | fim=PREFIXO | nivel=N | sem_titulo | trocar=a=>b;;c=>d
      copia do arquivo as linhas entre o título que começa com "inicio" e o que começa com "fim"
      (exclusivo), deslocando os títulos para que o primeiro fique no nível N.
  @figura ARQUIVO.png | legenda | largura_max_cm | altura_max_cm
                                                     figura numerada ("Figura n — legenda")
  Tabela: legenda                                    legenda da tabela imediatamente acima
  @paisagem / @retrato                               nova seção com a orientação indicada
  @quebra                                            o bloco seguinte começa em página nova
  @sumario                                           sumário (atualizado depois pelo Word)
Blocos ```mermaid são ignorados: os diagramas da entrega estão em PlantUML (pasta diagramas).
"""
import math
import os
import re
import sys

from docx import Document
from docx.enum.section import WD_ORIENT, WD_SECTION
from docx.enum.table import WD_TABLE_ALIGNMENT
from docx.enum.text import WD_ALIGN_PARAGRAPH, WD_BREAK, WD_TAB_ALIGNMENT
from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from docx.shared import Cm, Pt, RGBColor
from PIL import Image

BASE = os.path.dirname(os.path.abspath(__file__))
TEXTO = os.path.join(BASE, "texto")
DIAGRAMAS = os.path.join(BASE, "diagramas")
DOCS = os.path.dirname(BASE)

AZUL = RGBColor(0x1F, 0x38, 0x64)
AZUL_HEX = "1F3864"
CINZA = RGBColor(0x6B, 0x6B, 0x6B)
FONTE = "Calibri"
MONO = "Consolas"
MARGEM = 2.0  # cm
A4 = (21.0, 29.7)

ARQUIVOS = ["00_apresentacao.md", "01_tp1.md", "02_tp2.md", "03_tp3.md", "04_tp4.md", "05_tp5.md", "06_dinamico.md"]


# ----------------------------------------------------------------------------- utilidades de XML
def sombrear(celula_ou_par, cor):
    shd = OxmlElement("w:shd")
    shd.set(qn("w:val"), "clear")
    shd.set(qn("w:color"), "auto")
    shd.set(qn("w:fill"), cor)
    alvo = celula_ou_par._tc.get_or_add_tcPr() if hasattr(celula_ou_par, "_tc") else celula_ou_par._p.get_or_add_pPr()
    alvo.append(shd)


def borda_inferior(paragrafo, cor=AZUL_HEX, tamanho=6):
    ppr = paragrafo._p.get_or_add_pPr()
    bdr = OxmlElement("w:pBdr")
    b = OxmlElement("w:bottom")
    b.set(qn("w:val"), "single")
    b.set(qn("w:sz"), str(tamanho))
    b.set(qn("w:space"), "2")
    b.set(qn("w:color"), cor)
    bdr.append(b)
    ppr.append(bdr)


def campo(paragrafo, instrucao, texto_previo=""):
    def run_com(el):
        r = paragrafo.add_run()
        r._r.append(el)
        return r
    ini = OxmlElement("w:fldChar"); ini.set(qn("w:fldCharType"), "begin")
    ins = OxmlElement("w:instrText"); ins.set(qn("xml:space"), "preserve"); ins.text = instrucao
    sep = OxmlElement("w:fldChar"); sep.set(qn("w:fldCharType"), "separate")
    fim = OxmlElement("w:fldChar"); fim.set(qn("w:fldCharType"), "end")
    run_com(ini); run_com(ins); run_com(sep)
    if texto_previo:
        paragrafo.add_run(texto_previo)
    run_com(fim)


def bordas_tabela(tabela, cor="BFC8D6"):
    tblpr = tabela._tbl.tblPr
    bordas = OxmlElement("w:tblBorders")
    for lado in ("top", "left", "bottom", "right", "insideH", "insideV"):
        e = OxmlElement(f"w:{lado}")
        e.set(qn("w:val"), "single"); e.set(qn("w:sz"), "4"); e.set(qn("w:space"), "0"); e.set(qn("w:color"), cor)
        bordas.append(e)
    tblpr.append(bordas)
    margens = OxmlElement("w:tblCellMar")
    for lado, v in (("top", 30), ("bottom", 30), ("left", 70), ("right", 70)):
        e = OxmlElement(f"w:{lado}"); e.set(qn("w:w"), str(v)); e.set(qn("w:type"), "dxa"); margens.append(e)
    tblpr.append(margens)
    layout = OxmlElement("w:tblLayout"); layout.set(qn("w:type"), "fixed"); tblpr.append(layout)


def repetir_cabecalho(linha):
    trpr = linha._tr.get_or_add_trPr()
    e = OxmlElement("w:tblHeader"); e.set(qn("w:val"), "true"); trpr.append(e)


def nao_quebrar_linha(linha):
    trpr = linha._tr.get_or_add_trPr()
    e = OxmlElement("w:cantSplit"); e.set(qn("w:val"), "true"); trpr.append(e)


# ----------------------------------------------------------------------------- texto em linha
TOKEN = re.compile(r"(\*\*.+?\*\*|`[^`]+`|\[[^\]]+\]\([^)]*\)|(?<![\w*])\*(?!\s)[^*]+?(?<!\s)\*(?![\w*])|<br\s*/?>)")


def limpar(texto):
    return (texto.replace("&nbsp;", " ").replace("&lt;", "<").replace("&gt;", ">").replace("&amp;", "&")
            .replace("\\|", "|"))


def em_linha(paragrafo, texto, negrito=False, italico=False, tamanho=None, cor=None):
    texto = limpar(texto)
    for parte in TOKEN.split(texto):
        if not parte:
            continue
        if re.fullmatch(r"<br\s*/?>", parte):
            paragrafo.add_run().add_break()
        elif parte.startswith("**") and parte.endswith("**") and len(parte) > 4:
            em_linha(paragrafo, parte[2:-2], True, italico, tamanho, cor)
        elif parte.startswith("`") and parte.endswith("`") and len(parte) > 2:
            r = paragrafo.add_run(parte[1:-1])
            r.font.name = MONO
            r._element.rPr.rFonts.set(qn("w:eastAsia"), MONO)
            r.font.size = Pt((tamanho or 10.5) - 1)
            r.font.color.rgb = cor or RGBColor(0x24, 0x3B, 0x5E)
            r.bold = negrito
        elif parte.startswith("[") and "](" in parte:
            em_linha(paragrafo, parte[1:parte.index("](")], negrito, italico, tamanho, cor)
        elif parte.startswith("*") and parte.endswith("*") and len(parte) > 2:
            em_linha(paragrafo, parte[1:-1], negrito, True, tamanho, cor)
        else:
            r = paragrafo.add_run(parte)
            r.bold = negrito or None
            r.italic = italico or None
            if tamanho:
                r.font.size = Pt(tamanho)
            if cor:
                r.font.color.rgb = cor


def texto_puro(texto):
    t = re.sub(r"\[([^\]]+)\]\([^)]*\)", r"\1", limpar(texto))
    return t.replace("**", "").replace("`", "")


# ----------------------------------------------------------------------------- leitura e inclusão
def ler(caminho):
    with open(caminho, encoding="utf-8") as f:
        return f.read().replace("\r\n", "\n").split("\n")


def incluir(argumentos):
    partes = [p.strip() for p in argumentos.split("|")]
    arquivo = os.path.normpath(os.path.join(TEXTO, partes[0]))
    opcoes = {}
    for p in partes[1:]:
        if "=" in p:
            k, v = p.split("=", 1)
            opcoes[k.strip()] = v.strip()
        else:
            opcoes[p] = True
    linhas = ler(arquivo)
    ini = next(i for i, l in enumerate(linhas) if l.startswith(opcoes["inicio"]))
    fim = len(linhas)
    if "fim" in opcoes:
        fim = next(i for i, l in enumerate(linhas) if i > ini and l.startswith(opcoes["fim"]))
    trecho = linhas[ini:fim]
    if "pular" in opcoes:  # remove subseções inteiras: pular=### 7.4;;### 2.9
        for alvo in opcoes["pular"].split(";;"):
            alvo = alvo.strip()
            idx = [i for i, l in enumerate(trecho) if l.startswith(alvo)]
            if not idx:
                raise ValueError(f"pular: não achei {alvo!r} em {arquivo}")
            a = idx[0]
            nivel_alvo = len(alvo) - len(alvo.lstrip("#"))
            b = next((j for j in range(a + 1, len(trecho))
                      if re.match(r"^(#{1,6})\s", trecho[j]) and len(re.match(r"^(#+)", trecho[j]).group(1)) <= nivel_alvo),
                     len(trecho))
            del trecho[a:b]
    nivel_origem = len(re.match(r"^(#*)", trecho[0]).group(1)) or 1
    delta = int(opcoes.get("nivel", nivel_origem)) - nivel_origem
    if opcoes.get("sem_titulo"):
        trecho = trecho[1:]
    saida = []
    for l in trecho:
        m = re.match(r"^(#{1,6})(\s.*)$", l)
        if m:
            l = "#" * max(1, len(m.group(1)) + delta) + m.group(2)
        saida.append(l)
    texto = "\n".join(saida)
    for par in opcoes.get("trocar", "").split(";;"):
        if "=>" in par:
            a, b = par.split("=>", 1)
            if a not in texto:
                raise ValueError(f"trocar: não achei {a!r} em {arquivo}")
            texto = texto.replace(a, b)
    return texto.split("\n")


def expandir(linhas):
    saida = []
    for l in linhas:
        if l.startswith("@incluir "):
            saida.extend(expandir(incluir(l[len("@incluir "):])))
        else:
            saida.append(l)
    return saida


# ----------------------------------------------------------------------------- documento
class Gerador:
    def __init__(self):
        self.doc = Document()
        self.paisagem = False
        self.quebra = False
        self.cont = [0] * 6
        self.n_fig = 0
        self.n_tab = 0
        self._estilos()
        s = self.doc.sections[0]
        s.page_width, s.page_height = Cm(A4[0]), Cm(A4[1])
        for lado in ("left_margin", "right_margin", "top_margin", "bottom_margin"):
            setattr(s, lado, Cm(MARGEM))
        s.header_distance = Cm(1.0)
        s.footer_distance = Cm(1.0)

    # medidas da área útil
    def largura(self):
        return (A4[1] if self.paisagem else A4[0]) - 2 * MARGEM

    def altura(self):
        return (A4[0] if self.paisagem else A4[1]) - 2 * MARGEM

    def _estilos(self):
        st = self.doc.styles
        normal = st["Normal"]
        normal.font.name = FONTE
        normal.element.rPr.rFonts.set(qn("w:eastAsia"), FONTE)
        normal.font.size = Pt(10.5)
        pf = normal.paragraph_format
        pf.space_after = Pt(5)
        pf.space_before = Pt(0)
        pf.line_spacing = 1.12
        for nome, tam, antes, depois in (("Heading 1", 17, 0, 10), ("Heading 2", 13.5, 14, 5),
                                         ("Heading 3", 11.5, 10, 4), ("Heading 4", 10.5, 8, 3)):
            h = st[nome]
            h.font.name = FONTE
            rf = h.element.rPr.rFonts  # troca a fonte do tema pela do documento
            for att in ("w:ascii", "w:hAnsi", "w:eastAsia", "w:cs"):
                rf.set(qn(att), FONTE)
            for att in ("w:asciiTheme", "w:hAnsiTheme", "w:eastAsiaTheme", "w:cstheme"):
                if rf.get(qn(att)) is not None:
                    del rf.attrib[qn(att)]
            h.font.size = Pt(tam)
            h.font.bold = True
            h.font.italic = False
            h.font.color.rgb = AZUL
            h.paragraph_format.space_before = Pt(antes)
            h.paragraph_format.space_after = Pt(depois)
            h.paragraph_format.keep_with_next = True
        st["Heading 1"].paragraph_format.page_break_before = True
        # sem as tabulações padrão do estilo, o número da página vai para a tabulação à direita
        st["Footer"].paragraph_format.tab_stops.clear_all()
        for nome in ("List Bullet", "List Bullet 2"):
            st[nome].font.name = FONTE
            st[nome].paragraph_format.space_after = Pt(2)

    # ------------------------------------------------------------------ peças
    def capa(self):
        d = self.doc
        s = d.sections[0]
        s.different_first_page_header_footer = True
        for _ in range(3):
            d.add_paragraph()
        p = d.add_paragraph(); p.alignment = WD_ALIGN_PARAGRAPH.CENTER
        r = p.add_run("Teste de Performance V"); r.font.size = Pt(28); r.font.name = "Calibri Light"
        p = d.add_paragraph(); p.alignment = WD_ALIGN_PARAGRAPH.CENTER
        r = p.add_run("Entrega final: consolidado do TP1 ao TP5"); r.font.size = Pt(15); r.font.color.rgb = CINZA
        logo = os.path.join(BASE, "recursos", "logo_infnet.png")
        if os.path.exists(logo):
            d.add_paragraph()
            p = d.add_paragraph(); p.alignment = WD_ALIGN_PARAGRAPH.CENTER
            p.add_run().add_picture(logo, width=Cm(5.5))
        for _ in range(6):
            d.add_paragraph()
        for linha in ("Disciplina: Projeto de Bloco – Desenvolvimento Back-End [26E3_5]", "",
                      "Nome: André Luís Silva da Motta Mesquita", "", "", "",
                      "Rio de Janeiro, 8 de dezembro de 2026"):
            p = d.add_paragraph(linha)
            p.paragraph_format.space_after = Pt(6)
        # rodapé das demais páginas
        rod = s.footer.paragraphs[0]
        rod.paragraph_format.tab_stops.add_tab_stop(Cm(A4[0] - 2 * MARGEM), WD_TAB_ALIGNMENT.RIGHT)
        r = rod.add_run("IntelliLine · Entrega final (TP1 a TP5) · André Mesquita\t")
        r.font.size = Pt(8.5); r.font.color.rgb = CINZA
        campo(rod, "PAGE", "1")
        for r in rod.runs:
            r.font.size = Pt(8.5); r.font.color.rgb = CINZA
        borda_sup = OxmlElement("w:pBdr"); t = OxmlElement("w:top")
        t.set(qn("w:val"), "single"); t.set(qn("w:sz"), "4"); t.set(qn("w:space"), "4"); t.set(qn("w:color"), "BFC8D6")
        borda_sup.append(t); rod._p.get_or_add_pPr().append(borda_sup)

    def sumario(self):
        p = self.doc.add_paragraph()
        p.paragraph_format.page_break_before = True
        r = p.add_run("Sumário"); r.bold = True; r.font.size = Pt(17); r.font.color.rgb = AZUL
        borda_inferior(p)
        p = self.doc.add_paragraph()
        campo(p, 'TOC \\o "1-2" \\h \\z \\u', "Clique com o botão direito e escolha Atualizar campo.")

    def nova_secao(self, paisagem):
        if paisagem == self.paisagem:
            return
        s = self.doc.add_section(WD_SECTION.NEW_PAGE)
        s.orientation = WD_ORIENT.LANDSCAPE if paisagem else WD_ORIENT.PORTRAIT
        w, h = (A4[1], A4[0]) if paisagem else A4
        s.page_width, s.page_height = Cm(w), Cm(h)
        s.different_first_page_header_footer = False
        self.paisagem = paisagem
        # o rodapé herda da seção anterior; a tabulação à direita acompanha a largura
        rod = s.footer
        rod.is_linked_to_previous = False
        p = rod.paragraphs[0]
        p.paragraph_format.tab_stops.add_tab_stop(Cm(self.largura()), WD_TAB_ALIGNMENT.RIGHT)
        r = p.add_run("IntelliLine · Entrega final (TP1 a TP5) · André Mesquita\t")
        campo(p, "PAGE", "1")
        for r in p.runs:
            r.font.size = Pt(8.5); r.font.color.rgb = CINZA
        bs = OxmlElement("w:pBdr"); t = OxmlElement("w:top")
        t.set(qn("w:val"), "single"); t.set(qn("w:sz"), "4"); t.set(qn("w:space"), "4"); t.set(qn("w:color"), "BFC8D6")
        bs.append(t); p._p.get_or_add_pPr().append(bs)

    def novo_paragrafo(self, estilo=None):
        """Parágrafo novo; se houve @quebra, ele começa a página seguinte."""
        p = self.doc.add_paragraph(style=estilo)
        if self.quebra:
            p.paragraph_format.page_break_before = True
            self.quebra = False
        return p

    def titulo(self, nivel, texto):
        numerar = not texto.rstrip().endswith("{-}")
        texto = texto.replace("{-}", "").strip()
        texto = re.sub(r"^\d+(\.\d+)*\.?\s+", "", texto)
        if numerar and nivel <= 3:
            self.cont[nivel - 1] += 1
            for i in range(nivel, 6):
                self.cont[i] = 0
            num = ".".join(str(c) for c in self.cont[:nivel])
            texto = f"{num}{'.' if nivel == 1 else ''} {texto}"
        p = self.novo_paragrafo(f"Heading {min(nivel, 4)}")
        em_linha(p, texto)
        if nivel == 1:
            borda_inferior(p)
        return p

    def paragrafo(self, texto, estilo=None, recuo=0):
        p = self.novo_paragrafo(estilo)
        if estilo is None:
            p.alignment = WD_ALIGN_PARAGRAPH.JUSTIFY
        if recuo:
            p.paragraph_format.left_indent = Cm(recuo)
        em_linha(p, texto)
        return p

    def lista(self, itens):
        for nivel, marcador, texto in itens:
            if marcador in ("*", "-"):
                p = self.doc.add_paragraph(style="List Bullet" if nivel == 0 else "List Bullet 2")
                em_linha(p, texto)
            else:
                p = self.doc.add_paragraph()
                p.paragraph_format.left_indent = Cm(0.9 + 0.6 * nivel)
                p.paragraph_format.first_line_indent = Cm(-0.6)
                p.paragraph_format.space_after = Pt(2)
                em_linha(p, marcador + "\t" + texto)
                p.paragraph_format.tab_stops.add_tab_stop(Cm(0.9 + 0.6 * nivel))
            p.alignment = WD_ALIGN_PARAGRAPH.LEFT

    def codigo(self, linhas):
        p = self.doc.add_paragraph()
        sombrear(p, "F3F5F8")
        p.paragraph_format.left_indent = Cm(0.2)
        p.paragraph_format.space_after = Pt(8)
        p.paragraph_format.line_spacing = 1.0
        for i, l in enumerate(linhas):
            r = p.add_run(l if l else " ")
            r.font.name = MONO
            r._element.rPr.rFonts.set(qn("w:eastAsia"), MONO)
            r.font.size = Pt(7.5)
            if i < len(linhas) - 1:
                r.add_break()

    def nota(self, texto):
        p = self.paragrafo(texto)
        sombrear(p, "FFF8E1")
        p.paragraph_format.left_indent = Cm(0.3)
        p.paragraph_format.right_indent = Cm(0.3)
        return p

    def legenda(self, prefixo, texto):
        p = self.doc.add_paragraph()
        p.alignment = WD_ALIGN_PARAGRAPH.CENTER
        p.paragraph_format.space_before = Pt(3)
        p.paragraph_format.space_after = Pt(10)
        em_linha(p, f"{prefixo} — {texto}", italico=True, tamanho=8.5, cor=CINZA)

    def figura(self, argumentos):
        partes = [p.strip() for p in argumentos.split("|")]
        caminho = os.path.join(DIAGRAMAS, partes[0])
        legenda = partes[1] if len(partes) > 1 else ""
        largura_max = float(partes[2]) if len(partes) > 2 and partes[2] else self.largura()
        alt_max = float(partes[3]) if len(partes) > 3 and partes[3] else self.altura() - 2.2
        with Image.open(caminho) as im:
            w, h = im.size
            dpi = im.info.get("dpi", (150, 150))[0] or 150
        natural = w / float(dpi) * 2.54 * 1.25  # até 125% do tamanho nativo
        largura = min(largura_max, self.largura(), natural, alt_max * w / h)
        p = self.novo_paragrafo()
        p.alignment = WD_ALIGN_PARAGRAPH.CENTER
        p.paragraph_format.keep_with_next = True
        p.paragraph_format.space_before = Pt(4)
        p.paragraph_format.space_after = Pt(0)
        p.add_run().add_picture(caminho, width=Cm(largura))
        self.n_fig += 1
        self.legenda(f"Figura {self.n_fig}", legenda)

    def _larguras(self, cab, corpo, tam):
        """Largura das colunas: nenhuma coluna fica mais estreita que a sua maior palavra
        (até 4 cm), e o espaço que sobra vai para as colunas com mais texto."""
        n = len(cab)
        cm_char = tam * 0.0185  # largura média de um caractere em Calibri, em cm
        folga = 0.32            # margens internas da célula
        minimos, desejados, pesos = [], [], []
        for j in range(n):
            textos = [texto_puro(cab[j])] + [texto_puro(r[j]) for r in corpo]
            palavra = max((len(w) for t in textos for w in t.split()), default=1)
            maior = max(len(t) for t in textos)
            medio = sum(len(t) for t in textos) / len(textos)
            minimos.append(min(palavra * cm_char + folga, 4.0))
            desejados.append(max(maior * cm_char + folga, minimos[-1]))
            pesos.append(max(medio, 1.0))
        largura = self.largura()
        if sum(desejados) <= largura:
            return [d * largura / sum(desejados) for d in desejados]
        if sum(minimos) >= largura:
            return [m * largura / sum(minimos) for m in minimos]
        larguras = minimos[:]
        livres = set(range(n))
        resto = largura - sum(larguras)
        while resto > 1e-6 and livres:
            total = sum(pesos[j] for j in livres)
            sobra = 0.0
            for j in list(livres):
                novo = larguras[j] + resto * pesos[j] / total
                if novo >= desejados[j]:
                    sobra += novo - desejados[j]
                    larguras[j] = desejados[j]
                    livres.discard(j)
                else:
                    larguras[j] = novo
            resto = sobra
        return larguras

    def tabela(self, linhas, legenda=None):
        def celulas(l):
            l = l.strip()
            if l.startswith("|"):
                l = l[1:]
            if l.endswith("|") and not l.endswith("\\|"):
                l = l[:-1]
            return [c.strip() for c in re.split(r"(?<!\\)\|", l)]
        cab = celulas(linhas[0])
        corpo = [celulas(l) for l in linhas[2:]]
        n = len(cab)
        corpo = [(r + [""] * n)[:n] for r in corpo]
        tam = 9 if n <= 5 else 8 if n <= 8 else 7 if n <= 12 else 6.5
        larguras = self._larguras(cab, corpo, tam)
        t = self.doc.add_table(rows=1 + len(corpo), cols=n)
        t.alignment = WD_TABLE_ALIGNMENT.CENTER
        t.autofit = False
        bordas_tabela(t)
        inteira = len(corpo) <= 6  # tabela curta não se divide entre páginas
        for i, linha in enumerate([cab] + corpo):
            row = t.rows[i]
            nao_quebrar_linha(row)
            if i == 0:
                repetir_cabecalho(row)
            for j, texto in enumerate(linha):
                c = row.cells[j]
                c.width = Cm(larguras[j])
                p = c.paragraphs[0]
                p.paragraph_format.space_after = Pt(0)
                p.paragraph_format.line_spacing = 1.0
                p.alignment = WD_ALIGN_PARAGRAPH.LEFT
                # o cabeçalho nunca fica sozinho no pé da página
                if i == 0 or (inteira and i < len(corpo)) or (legenda and i == len(corpo)):
                    p.paragraph_format.keep_with_next = True
                if i == 0:
                    sombrear(c, AZUL_HEX)
                    em_linha(p, texto, negrito=True, tamanho=tam, cor=RGBColor(0xFF, 0xFF, 0xFF))
                else:
                    if i % 2 == 0:
                        sombrear(c, "F2F5FA")
                    em_linha(p, texto, tamanho=tam)
        for j, col in enumerate(t.columns):
            col.width = Cm(larguras[j])
        if legenda:
            self.n_tab += 1
            self.legenda(f"Tabela {self.n_tab}", legenda)
        else:
            self.doc.add_paragraph().paragraph_format.space_after = Pt(2)

    # ------------------------------------------------------------------ processamento
    def processar(self, linhas):
        i = 0
        par = []

        def soltar():
            if par:
                self.paragrafo(" ".join(s.strip() for s in par))
                par.clear()

        while i < len(linhas):
            l = linhas[i]
            s = l.strip()
            if not s or s == "---":
                soltar(); i += 1; continue
            if s.startswith("```"):
                soltar()
                lang = s[3:].strip().lower()
                j = i + 1
                bloco = []
                while j < len(linhas) and not linhas[j].strip().startswith("```"):
                    bloco.append(linhas[j]); j += 1
                if lang != "mermaid":
                    self.codigo(bloco)
                i = j + 1; continue
            m = re.match(r"^(#{1,6})\s+(.*)$", l)
            if m:
                soltar(); self.titulo(len(m.group(1)), m.group(2)); i += 1; continue
            if s.startswith("@"):
                soltar()
                cmd, _, arg = s[1:].partition(" ")
                if cmd == "figura":
                    self.figura(arg)
                elif cmd == "paisagem":
                    self.nova_secao(True)
                elif cmd == "retrato":
                    self.nova_secao(False)
                elif cmd == "quebra":
                    self.quebra = True
                elif cmd == "sumario":
                    self.sumario()
                else:
                    raise ValueError(f"diretiva desconhecida: {s}")
                i += 1; continue
            if s.startswith("|"):
                soltar()
                bloco = []
                while i < len(linhas) and linhas[i].strip().startswith("|"):
                    bloco.append(linhas[i]); i += 1
                legenda = None
                k = i
                while k < len(linhas) and not linhas[k].strip():
                    k += 1
                if k < len(linhas) and linhas[k].strip().startswith("Tabela:"):
                    legenda = linhas[k].strip()[len("Tabela:"):].strip()
                    i = k + 1
                self.tabela(bloco, legenda); continue
            if s.startswith(">"):
                soltar()
                bloco = []
                while i < len(linhas) and linhas[i].strip().startswith(">"):
                    bloco.append(linhas[i].strip()[1:].strip()); i += 1
                self.nota(" ".join(bloco)); continue
            m = re.match(r"^(\s*)([*-]|\d+\.)\s+(.*)$", l)
            if m and not s.startswith("**"):
                soltar()
                itens = []
                while i < len(linhas):
                    m = re.match(r"^(\s*)([*-]|\d+\.)\s+(.*)$", linhas[i])
                    if not m or linhas[i].strip().startswith("**"):
                        break
                    itens.append((len(m.group(1)) // 2, m.group(2), m.group(3)))
                    i += 1
                self.lista(itens); continue
            par.append(l); i += 1
        soltar()

    def gerar(self, saida):
        self.capa()
        linhas = []
        for nome in ARQUIVOS:
            linhas.extend(expandir(ler(os.path.join(TEXTO, nome))))
            linhas.append("")
        self.processar(linhas)
        self.doc.core_properties.title = "IntelliLine — Entrega final (TP1 a TP5)"
        self.doc.core_properties.author = "André Luís Silva da Motta Mesquita"
        self.doc.save(saida)
        print(f"{saida}: {self.n_fig} figuras, {self.n_tab} tabelas com legenda")


if __name__ == "__main__":
    Gerador().gerar(sys.argv[1] if len(sys.argv) > 1 else os.path.join(BASE, "Andre_Mesquita_PB_TP5.docx"))
