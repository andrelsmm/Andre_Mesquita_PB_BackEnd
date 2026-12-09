"""Gera a apresentação da entrega final (PowerPoint, 16:9).

Uso: python gerar_pptx.py [saida.pptx]

Roteiro: capa, objetivo, funcionamento (2), diagramas de classes (2), diagramas de sequência (3),
máquinas de estado (2) e conclusão. Os diagramas resumidos para projeção estão em
diagramas/apresentacao (fontes .puml ao lado das imagens); as máquinas de estado vêm de diagramas/.
As falas sugeridas ficam nas anotações de cada slide.
"""
import os
import sys

from lxml import etree
from PIL import Image
from pptx import Presentation
from pptx.dml.color import RGBColor
from pptx.enum.dml import MSO_LINE
from pptx.enum.shapes import MSO_CONNECTOR, MSO_SHAPE
from pptx.enum.text import MSO_ANCHOR, MSO_AUTO_SIZE, PP_ALIGN
from pptx.oxml.ns import qn
from pptx.util import Emu, Inches, Pt

BASE = os.path.dirname(os.path.abspath(__file__))
DIAGRAMAS = os.path.join(BASE, "diagramas")
APRESENTACAO = os.path.join(DIAGRAMAS, "apresentacao")

# Paleta dos diagramas (azul-marinho e azul-claro) com o âmbar de sinalização industrial como destaque.
ESCURO = "1F3864"
CARTAO_ESCURO = "2C4C80"
AZUL_CLARO = "DEEAF6"
CARTAO = "F2F5FA"
BORDA = "C9D3E3"
TEXTO = "1B2631"
CINZA = "5B6B82"
AMBAR = "F5A623"
AMBAR_TEXTO = "A86400"   # âmbar escurecido, legível sobre fundo branco
AMBAR_CLARO = "FEF3E2"
VERMELHO = "C0392B"
VERMELHO_CLARO = "FDEDEC"
BRANCO = "FFFFFF"
FONTE = "Calibri"

L, R = 0.6, 12.733          # margens esquerda e direita (pol.)
LARGURA = R - L
TOPO = 1.75                 # início do conteúdo
CAIXA = (L, 1.7, 8.35, 5.35)  # área do diagrama nos slides com diagrama à esquerda e texto à direita
TOTAL_SLIDES = 12


def cor(h):
    return RGBColor.from_string(h)


# ----------------------------------------------------------------------------- peças
def par(conteudo, tam=16, cor_=TEXTO, negrito=False, italico=False, alinhar=PP_ALIGN.LEFT, depois=0,
        espacado=False):
    runs = conteudo if isinstance(conteudo, list) else [(conteudo, {})]
    return dict(runs=runs, tam=tam, cor=cor_, negrito=negrito, italico=italico, alinhar=alinhar,
                depois=depois, espacado=espacado)


def preencher(tf, paragrafos):
    for i, p_ in enumerate(paragrafos):
        p = tf.paragraphs[0] if i == 0 else tf.add_paragraph()
        p.alignment = p_["alinhar"]
        if p_["depois"]:
            p.space_after = Pt(p_["depois"])
        for texto_, op in p_["runs"]:
            r = p.add_run()
            r.text = texto_
            f = r.font
            f.name = FONTE
            f.size = Pt(op.get("tam", p_["tam"]))
            f.bold = op.get("negrito", p_["negrito"])
            f.italic = op.get("italico", p_["italico"])
            f.color.rgb = cor(op.get("cor", p_["cor"]))
            if p_["espacado"]:
                r._r.get_or_add_rPr().set("spc", "150")


def texto(sl, x, y, w, h, paragrafos, nome, ancora=MSO_ANCHOR.TOP):
    tb = sl.shapes.add_textbox(Inches(x), Inches(y), Inches(w), Inches(h))
    tb.name = nome
    tf = tb.text_frame
    tf.word_wrap = True
    tf.auto_size = MSO_AUTO_SIZE.NONE
    tf.margin_left = tf.margin_right = tf.margin_top = tf.margin_bottom = 0
    tf.vertical_anchor = ancora
    preencher(tf, paragrafos if isinstance(paragrafos, list) else [paragrafos])
    return tb


def forma(sl, tipo, x, y, w, h, preench, nome, linha=None, paragrafos=None, ancora=MSO_ANCHOR.MIDDLE,
          raio=0.08, margem=0.08):
    s = sl.shapes.add_shape(tipo, Inches(x), Inches(y), Inches(w), Inches(h))
    s.name = nome
    s.shadow.inherit = False
    if preench:
        s.fill.solid()
        s.fill.fore_color.rgb = cor(preench)
    else:
        s.fill.background()
    if linha:
        s.line.color.rgb = cor(linha)
        s.line.width = Pt(1)
    else:
        s.line.fill.background()
    if tipo == MSO_SHAPE.ROUNDED_RECTANGLE:
        s.adjustments[0] = raio
    tf = s.text_frame
    tf.margin_left = tf.margin_right = Inches(margem)
    tf.margin_top = tf.margin_bottom = Inches(0.04)
    tf.vertical_anchor = ancora
    tf.word_wrap = True
    if paragrafos:
        preencher(tf, paragrafos if isinstance(paragrafos, list) else [paragrafos])
    return s


def circulo(sl, x, y, d, rotulo, nome, preench=AMBAR, cor_txt=ESCURO, tam=18):
    s = forma(sl, MSO_SHAPE.OVAL, x, y, d, d, preench, nome,
              paragrafos=par(rotulo, tam, cor_txt, negrito=True, alinhar=PP_ALIGN.CENTER), margem=0)
    s.text_frame.margin_top = s.text_frame.margin_bottom = 0
    return s


def seta(sl, x1, y1, x2, y2, nome, tracejada=False, cor_=CINZA, espessura=1.75):
    c = sl.shapes.add_connector(MSO_CONNECTOR.STRAIGHT, Inches(x1), Inches(y1), Inches(x2), Inches(y2))
    c.name = nome
    c.line.color.rgb = cor(cor_)
    c.line.width = Pt(espessura)
    if tracejada:
        c.line.dash_style = MSO_LINE.DASH
    ln = c.line._get_or_add_ln()
    etree.SubElement(ln, qn("a:tailEnd")).set("type", "triangle")
    return c


def figura(sl, caminho, x, y, w, h, nome, descricao, alinhar_v="topo"):
    """Insere a imagem inteira dentro da caixa (x, y, w, h), sem distorcer; devolve (x, y, w, h) ocupados."""
    lw, lh = Image.open(caminho).size
    escala = min(w / lw, h / lh)
    fw, fh = lw * escala, lh * escala
    fy = y + (h - fh) / 2 if alinhar_v == "centro" else y
    pic = sl.shapes.add_picture(caminho, Inches(x), Inches(fy), width=Inches(fw), height=Inches(fh))
    pic.name = nome
    pic._element.nvPicPr.cNvPr.set("descr", descricao)
    return x, fy, fw, fh


def ponto(sl, x, y, w, n, titulo, corpo, nome, tam_titulo=17, tam_corpo=15, d=0.5):
    """Item numerado: círculo âmbar, título em negrito e texto logo abaixo."""
    circulo(sl, x, y, d, str(n), f"Número {nome}", tam=16)
    xt = x + d + 0.25
    texto(sl, xt, y + 0.04, w - (xt - x), 1.6,
          [par(titulo, tam_titulo, ESCURO, True, depois=3), par(corpo, tam_corpo, TEXTO)], f"Texto {nome}")


class Deck:
    def __init__(self):
        self.prs = Presentation()
        self.prs.slide_width = Inches(13.333)
        self.prs.slide_height = Inches(7.5)
        self.layout = self.prs.slide_layouts[5]  # Somente título

    def slide(self, titulo, chamada="", escuro=False, notas="", y_titulo=0.72, tam_titulo=32):
        sl = self.prs.slides.add_slide(self.layout)
        n = len(self.prs.slides)
        if escuro:
            sl.background.fill.solid()
            sl.background.fill.fore_color.rgb = cor(ESCURO)
        if chamada:
            texto(sl, L, y_titulo - 0.32, LARGURA, 0.3,
                  par(chamada, 13, AMBAR if escuro else AMBAR_TEXTO, True, espacado=True), "Seção")
        t = sl.shapes.title
        t.left, t.top, t.width, t.height = Inches(L), Inches(y_titulo), Inches(LARGURA), Inches(0.75)
        tf = t.text_frame
        tf.auto_size = MSO_AUTO_SIZE.NONE
        tf.word_wrap = True
        tf.vertical_anchor = MSO_ANCHOR.MIDDLE
        tf.margin_left = tf.margin_right = tf.margin_top = tf.margin_bottom = 0
        tf.text = ""
        preencher(tf, [par(titulo, tam_titulo, BRANCO if escuro else ESCURO, negrito=True)])
        if n > 1:
            texto(sl, R - 1.0, 7.05, 1.0, 0.25,
                  par(f"{n} / {TOTAL_SLIDES}", 10, AZUL_CLARO if escuro else CINZA, alinhar=PP_ALIGN.RIGHT),
                  "Número do slide")
        sl.notes_slide.notes_text_frame.text = notas
        return sl

    def salvar(self, saida):
        cp = self.prs.core_properties
        cp.title = "IntelliLine: entrega final (TP1 a TP5)"
        cp.author = "André Luís Silva da Motta Mesquita"
        cp.subject = "Projeto de Bloco: Desenvolvimento Back-End [26E3_5]"
        self.prs.save(saida)


# ----------------------------------------------------------------------------- slides
def capa(d):
    sl = d.slide("IntelliLine", escuro=True, y_titulo=2.0, tam_titulo=60, notas=(
        "Boa noite. Vou apresentar o IntelliLine, o sistema de monitoramento de linhas de produção que desenvolvi "
        "ao longo dos cinco testes de performance. O roteiro: o objetivo, como o sistema funciona, os diagramas "
        "de classes, três diagramas de sequência que resumem o funcionamento, as máquinas de estado e a conclusão."))
    sl.shapes.title.width = Inches(8.0)
    texto(sl, L, 1.45, 8.0, 0.4, par("PROJETO DE BLOCO · DESENVOLVIMENTO BACK-END [26E3_5]", 14, AMBAR, True,
                                     espacado=True), "Disciplina")
    texto(sl, L, 3.05, 8.0, 1.0,
          par("Monitoramento de linhas de produção e indicadores de eficiência", 24, AZUL_CLARO), "Subtítulo")
    texto(sl, L, 4.2, 8.0, 0.5, par("Entrega final: consolidado do TP1 ao TP5", 18, AMBAR), "Entrega")
    texto(sl, L, 5.75, 8.0, 0.9, [par("André Luís Silva da Motta Mesquita", 18, BRANCO, True, depois=4),
                                  par("Rio de Janeiro, 8 de dezembro de 2026", 14, AZUL_CLARO)], "Autor e data")
    cx, cy, d_ = 10.9, 3.5, 3.1
    forma(sl, MSO_SHAPE.OVAL, cx - d_ / 2, cy - d_ / 2, d_, d_, BRANCO, "Fundo do logo")
    caminho = os.path.join(BASE, "recursos", "logo_infnet.png")
    lw, lh = Image.open(caminho).size
    w = 2.1
    h = w * lh / lw
    pic = sl.shapes.add_picture(caminho, Inches(cx - w / 2), Inches(cy - h / 2), width=Inches(w))
    pic.name = "Logo Infnet"
    pic._element.nvPicPr.cNvPr.set("descr", "Selo do Instituto Infnet")


def objetivo(d):
    sl = d.slide("Medir a eficiência da produção sem depender do papel", "OBJETIVO DO SISTEMA", notas=(
        "O objetivo do IntelliLine é registrar automaticamente o que cada máquina produz e quanto tempo fica "
        "parada, para calcular o OEE com dados confiáveis. O ponto de partida, no TP1, era o apontamento em papel: "
        "paradas curtas se perdiam e o indicador era calculado depois, sem como conferir. São três metas: registrar "
        "sem intervenção, explicar as perdas e medir com confiança."))
    forma(sl, MSO_SHAPE.ROUNDED_RECTANGLE, L, TOPO, 5.75, 3.0, ESCURO, "Cartão objetivo", raio=0.05)
    texto(sl, L + 0.35, TOPO, 5.05, 3.0, [
        par("OBJETIVO", 13, AMBAR, True, depois=8, espacado=True),
        par("Registrar automaticamente o que cada máquina produz e quanto tempo fica parada, para calcular o OEE "
            "com dados confiáveis e auditáveis.", 21, BRANCO)], "Texto objetivo", ancora=MSO_ANCHOR.MIDDLE)
    texto(sl, L, 5.0, 5.75, 1.0, [
        par("Ponto de partida, no TP1", 13, CINZA, True, depois=3),
        par("Apontamento em papel no fim do turno: paradas curtas se perdem e o OEE é calculado depois, sem como "
            "conferir a origem.", 15, TEXTO)], "Ponto de partida")
    for i, (num, rotulo) in enumerate((("5", "perfis"), ("9", "atores"), ("23", "requisitos"),
                                       ("18", "casos de uso"))):
        x = L + i * 1.44
        texto(sl, x, 6.2, 1.4, 0.45, par(num, 26, ESCURO, True), f"Número {rotulo}")
        texto(sl, x, 6.65, 1.4, 0.3, par(rotulo, 12, CINZA), f"Rótulo {rotulo}")
    metas = (("Registrar sem intervenção",
              "O dispositivo de coleta envia os eventos da máquina, e o sistema monta a linha do tempo: produção, "
              "parada e preparação."),
             ("Explicar as perdas",
              "O operador informa a causa de cada parada; uma falha de equipamento abre chamado na manutenção."),
             ("Medir com confiança",
              "Disponibilidade × Desempenho × Qualidade = OEE, por máquina, turno ou ordem. Corrigir não apaga o "
              "histórico."))
    for i, (titulo, corpo) in enumerate(metas):
        ponto(sl, 6.95, TOPO + 0.05 + i * 1.75, R - 6.95, i + 1, titulo, corpo, f"meta {i + 1}",
              tam_titulo=19, d=0.6)


def funcionamento_fluxo(d):
    sl = d.slide("Do sinal da máquina ao indicador de eficiência", "FUNCIONAMENTO DO SISTEMA · 1 DE 2", notas=(
        "O funcionamento segue o caminho do dado. O dispositivo de coleta envia estado e contador, e o sistema "
        "monta a linha do tempo de cada máquina. O operador classifica as paradas; se a causa é falha, abre-se "
        "chamado. As ordens vêm do ERP e recebem a produção, e a qualidade entra com refugo e contagem conferida. "
        "Com isso o sistema apura o OEE, que alimenta o painel, o Pareto e os relatórios. E nada é apagado: "
        "corrigir gera nova versão."))
    etapas = (("Coleta", "O dispositivo envia estado e contador; o sistema monta a linha do tempo da máquina",
               "UC01"),
              ("Classificação", "O operador informa a causa da parada; falha de equipamento abre chamado",
               "UC04 a UC07"),
              ("Ordens", "As ordens vêm do ERP e recebem a produção; refugo e contagem conferida entram na "
                         "qualidade", "UC08, UC10, UC11"),
              ("Apuração", "Disponibilidade × Desempenho × Qualidade = OEE, por máquina, turno ou ordem", "UC12"),
              ("Análise", "Painel em tempo real, Pareto de causas, comparativos e relatórios",
               "UC02, UC13, UC14, UC17"))
    gap = 0.4
    cw = (LARGURA - 4 * gap) / 5
    for i, (titulo, corpo, ucs) in enumerate(etapas):
        x = L + i * (cw + gap)
        forma(sl, MSO_SHAPE.ROUNDED_RECTANGLE, x, TOPO, cw, 3.75, CARTAO, f"Etapa {titulo}", linha=BORDA)
        circulo(sl, x + 0.22, TOPO + 0.22, 0.55, str(i + 1), f"Número etapa {i + 1}")
        texto(sl, x + 0.22, TOPO + 0.95, cw - 0.4, 0.4, par(titulo, 17, ESCURO, True), f"Título {titulo}")
        texto(sl, x + 0.22, TOPO + 1.4, cw - 0.4, 1.8, par(corpo, 15, TEXTO), f"Texto {titulo}")
        texto(sl, x + 0.22, TOPO + 3.05, cw - 0.4, 0.55, par(ucs, 12, CINZA, True), f"Casos de uso {titulo}",
              ancora=MSO_ANCHOR.BOTTOM)
        if i < 4:
            forma(sl, MSO_SHAPE.RIGHT_ARROW, x + cw + 0.07, TOPO + 1.7, gap - 0.14, 0.34, AMBAR,
                  f"Seta etapa {i + 1}")
    forma(sl, MSO_SHAPE.ROUNDED_RECTANGLE, L, 5.85, LARGURA, 0.95, AMBAR_CLARO, "Faixa histórico", raio=0.12)
    texto(sl, L + 0.3, 5.85, LARGURA - 0.6, 0.95, par([
        ("Nada é apagado. ", {"negrito": True}),
        ("Um período corrigido ganha nova versão, a apuração é refeita como nova versão e as anteriores continuam "
         "gravadas no CSV (RN03 e RN08).", {})], 16, TEXTO), "Texto histórico", ancora=MSO_ANCHOR.MIDDLE)


def funcionamento_perfis(d):
    sl = d.slide("Cada perfil faz a sua parte, por tela ou por API", "FUNCIONAMENTO DO SISTEMA · 2 DE 2", notas=(
        "São cinco perfis, e cada serviço confere o perfil antes de gravar qualquer coisa (RN10). O operador "
        "classifica paradas; o líder reclassifica, corrige e trata divergências; o PCP cuida dos cadastros e libera "
        "correções de períodos encerrados; a manutenção atende chamados; a gerência acompanha. Os perfis usam as 13 "
        "telas; o dispositivo e os sistemas externos usam a API. As duas portas chamam os mesmos 12 serviços, que "
        "gravam em CSV."))
    perfis = (("O", "Operador", "Classifica as paradas da sua máquina"),
              ("L", "Líder de Produção", "Reclassifica, corrige períodos, abre chamados e trata divergências"),
              ("P", "PCP", "Mantém cadastros e calendário e libera correções de período encerrado"),
              ("T", "Técnico de Manutenção", "Registra o atendimento e encerra o chamado"),
              ("G", "Gerência Industrial", "Acompanha o painel, os indicadores e as análises"))
    for i, (letra, nome, faz) in enumerate(perfis):
        y = TOPO + i * 1.03
        circulo(sl, L, y, 0.62, letra, f"Inicial {nome}", preench=ESCURO, cor_txt=BRANCO, tam=20)
        texto(sl, L + 0.85, y - 0.02, 5.7, 0.35, par(nome, 17, ESCURO, True), f"Perfil {nome}")
        texto(sl, L + 0.85, y + 0.33, 5.7, 0.6, par(faz, 15, TEXTO), f"Função {nome}")
    x0, w0 = 7.75, R - 7.75
    wb = (w0 - 0.3) / 2
    forma(sl, MSO_SHAPE.ROUNDED_RECTANGLE, x0, TOPO, wb, 1.3, AZUL_CLARO, "Telas", paragrafos=[
        par("13 telas", 18, ESCURO, True, alinhar=PP_ALIGN.CENTER, depois=2),
        par("Razor Pages, para os cinco perfis", 13, TEXTO, alinhar=PP_ALIGN.CENTER)])
    forma(sl, MSO_SHAPE.ROUNDED_RECTANGLE, x0 + wb + 0.3, TOPO, wb, 1.3, AZUL_CLARO, "API", paragrafos=[
        par("API REST", 18, ESCURO, True, alinhar=PP_ALIGN.CENTER, depois=2),
        par("11 controllers, para o dispositivo e os sistemas externos", 13, TEXTO, alinhar=PP_ALIGN.CENTER)])
    seta(sl, x0 + wb / 2, TOPO + 1.3, x0 + wb / 2, 3.55, "Telas chamam serviços")
    seta(sl, x0 + wb * 1.5 + 0.3, TOPO + 1.3, x0 + wb * 1.5 + 0.3, 3.55, "API chama serviços")
    forma(sl, MSO_SHAPE.ROUNDED_RECTANGLE, x0, 3.6, w0, 1.15, ESCURO, "Serviços", paragrafos=[
        par("12 serviços com as regras de negócio", 17, BRANCO, True, alinhar=PP_ALIGN.CENTER, depois=2),
        par("os mesmos para tela e API; conferem o perfil antes de gravar", 13, AZUL_CLARO,
            alinhar=PP_ALIGN.CENTER)])
    seta(sl, x0 + w0 / 2, 4.75, x0 + w0 / 2, 5.25, "Serviços gravam CSV")
    forma(sl, MSO_SHAPE.CAN, x0 + w0 / 2 - 1.5, 5.3, 3.0, 1.5, CARTAO, "Arquivos CSV", linha=BORDA, paragrafos=[
        par("21 arquivos CSV", 16, ESCURO, True, alinhar=PP_ALIGN.CENTER, depois=2),
        par("o banco só acrescenta linhas", 13, TEXTO, alinhar=PP_ALIGN.CENTER)])


def diagrama_com_texto(sl, arquivo, nome, descricao, itens, alinhar_v="topo", tam_titulo=16, tam_corpo=14,
                       passo=1.7):
    """Diagrama na área CAIXA, à esquerda, e itens numerados na coluna que sobra à direita."""
    x, y, w, h = CAIXA
    _, fy, fw, fh = figura(sl, arquivo, x, y, w, h, nome, descricao, alinhar_v=alinhar_v)
    xc = L + fw + 0.55
    for i, (titulo, corpo) in enumerate(itens):
        ponto(sl, xc, TOPO + 0.05 + i * passo, R - xc, i + 1, titulo, corpo, f"{nome} {i + 1}", tam_titulo,
              tam_corpo, 0.45)
    return fy, fw, fh


def classes_dominio(d):
    sl = d.slide("A linha do tempo da máquina é o centro do modelo", "DIAGRAMA DE CLASSES · 1 DE 2 · DOMÍNIO",
                 notas=(
        "O modelo tem 24 classes em seis pacotes; aqui está o núcleo. O dispositivo de coleta emite eventos, e os "
        "eventos originam períodos da máquina. PeriodoMaquina é abstrato: cada período é de produção, de parada ou "
        "de preparação. A parada é classificada por apontamentos e pode dar origem a um chamado, e a ordem de "
        "produção recebe os períodos. O ponto central é a autoassociação: um período corrigido não é alterado, é "
        "substituído por uma nova versão."))
    diagrama_com_texto(
        sl, os.path.join(APRESENTACAO, "apr_cls_dominio.png"), "Diagrama de classes do domínio",
        "Diagrama de classes com o núcleo do domínio: máquina, dispositivo, evento, período abstrato com três "
        "subclasses, ordem, apontamento, causa, chamado, correção e apuração",
        (("Núcleo do domínio",
          "14 das 24 classes, dos pacotes Cadastro, Operação, Qualidade, Manutenção e Análise"),
         ("Período é abstrato",
          "Produção, parada ou preparação: cada período termina onde o próximo começa (RN01)"),
         ("Versão, não edição",
          "O período corrigido é «substituído por» uma nova versão; o apontamento também é versionado (RN03)")))


def classes_camadas(d):
    sl = d.slide("As regras de negócio não conhecem o CSV", "DIAGRAMA DE CLASSES · 2 DE 2 · PROJETO", notas=(
        "Este é o diagrama das classes de projeto, com o caso das paradas como exemplo. A tela, pela PaginaBase, "
        "e a API, pelo controller, usam o mesmo contrato IServicoParadas. O serviço herda de ServicoBase, que "
        "confere o perfil, e só conhece a interface IContextoDados. Quem grava o CSV são os repositórios. Como "
        "Services não referencia Repositories, o compilador impede que uma regra dependa do arquivo, e trocar o "
        "CSV pelo Entity Framework seria uma classe nova e uma linha no Program.cs."))
    diagrama_com_texto(
        sl, os.path.join(APRESENTACAO, "apr_cls_camadas.png"), "Diagrama de classes de projeto",
        "Diagrama de classes de projeto: Web usa IServicoParadas; ServicoParadas implementa a interface e herda de "
        "ServicoBase, que usa IContextoDados; os repositórios CSV implementam as interfaces e gravam os arquivos",
        (("Services não referencia Repositories",
          "Os serviços dependem só das interfaces; o compilador impede que uma regra dependa do formato do "
          "arquivo"),
         ("Tela e API chamam o mesmo contrato",
          "PaginaBase e os controllers só traduzem a requisição; erros de regra viram 422, 403 ou 404"),
         ("CSV como banco, só acrescenta linhas",
          "Historico(id) relê as versões; trocar por EF Core seria um novo IContextoDados e uma linha no "
          "Program.cs")), tam_titulo=17, tam_corpo=15)


def sequencia(d, n, casos, arquivo, titulo, descricao, itens, notas, alinhar_v="centro"):
    sl = d.slide(titulo, f"DIAGRAMA DE SEQUÊNCIA · {n} DE 3 · {casos}", notas=notas)
    return sl, diagrama_com_texto(sl, os.path.join(APRESENTACAO, arquivo), f"Diagrama {arquivo}", descricao,
                                  itens, alinhar_v=alinhar_v)


def sequencia_coleta(d):
    sequencia(d, 1, "UC01", "apr_seq_coleta.png", "Coleta: os eventos viram a linha do tempo",
              "Diagrama de sequência resumido do UC01: o dispositivo envia o lote à API, o ServicoColeta grava os "
              "eventos novos e reconstrói a linha do tempo",
              (("Um lote por chamada",
                "Dispositivo desconhecido (404) ou evento inconsistente (422) recusa o lote inteiro"),
               ("Reenvio não duplica",
                "Sequência já recebida é descartada (RN06); marca de tempo no futuro fica retida"),
               ("A linha do tempo é refeita",
                "Mensagens a si mesmo viraram métodos privados; período fechado ganha nova versão (RN03)")),
              "O primeiro diagrama de sequência resume a coleta. O dispositivo envia um lote de eventos para a API; o "
              "serviço descarta o que já recebeu e grava o resto. Depois reconstrói a linha do tempo da máquina. As "
              "mensagens que o serviço manda a si mesmo viraram métodos privados, e o período fechado que muda ganha "
              "nova versão.")


def sequencia_parada(d):
    sequencia(d, 2, "UC04 E UC06", "apr_seq_parada.png", "Parada classificada, manutenção chamada",
              "Diagrama de sequência resumido do UC04: o operador classifica a parada, o ServicoParadas confere o "
              "perfil, cria o apontamento e, se a causa é falha de equipamento, abre o chamado",
              (("Perfil conferido primeiro",
                "ExigirPerfil vem antes de qualquer gravação: outro perfil recebe 403"),
               ("Apontamento nasce na versão 1",
                "Classificar é método de fábrica: valida a causa antes de criar o objeto"),
               ("Falha abre chamado sozinha",
                "Cria o chamado e o aviso à manutenção; se já há chamado aberto, reaproveita")),
              "O segundo mostra a parada. O operador escolhe a causa na tela; o serviço confere o perfil e chama o "
              "método de fábrica do apontamento, que valida antes de criar. Se a causa é falha de equipamento e não "
              "há chamado aberto, o próprio serviço abre o chamado e cria o aviso para a manutenção.")


def sequencia_correcao(d):
    sl, (fy, fw, fh) = sequencia(
        d, 3, "UC09 E UC12", "apr_seq_correcao.png", "Correção: o PCP libera e o OEE é refeito",
        "Diagrama de sequência resumido do UC09: a correção do líder fica pendente, o PCP libera, o período ganha "
        "nova versão e o ServicoIndicadores reapura",
        (("Período encerrado espera o PCP",
          "Mais de 7 dias: a correção do líder fica pendente (RN09), e ele não pode liberá-la (403)"),
         ("Nova versão, não edição",
          "NovaVersao e SubstituirPor: a versão 1 do período continua gravada (RN03)"),
         ("Reapuração automática",
          "ReapurarAfetadas grava nova versão de cada apuração atingida (RN08)")),
        "O terceiro fecha o ciclo. O líder atribui uma ordem a um período encerrado há mais de sete dias, e a "
        "correção fica pendente. O PCP libera; o período ganha a versão 2, a versão 1 continua gravada e o serviço "
        "de indicadores reapura. No cenário C4, executado contra os serviços reais, a apuração que não tinha OEE "
        "por falta da ordem passou a 83,33%.", alinhar_v="topo")
    y = fy + fh + 0.4
    h = 7.0 - y
    gap = 0.7
    larguras = ((fw - gap) * 0.42, (fw - gap) * 0.58)
    x = L
    for i, (fundo, rotulo, valor) in enumerate((
            (CARTAO, "CENÁRIO C4 · VERSÃO 1",
             [("apuração sem OEE: faltava a ordem do período", {})]),
            (AMBAR_CLARO, "CENÁRIO C4 · VERSÃO 2",
             [("OEE 83,33%", {"tam": 26, "negrito": True, "cor": ESCURO}),
              ("  desempenho 88,89%", {"tam": 14, "cor": CINZA})]))):
        cw = larguras[i]
        forma(sl, MSO_SHAPE.ROUNDED_RECTANGLE, x, y, cw, h, fundo, f"Apuração versão {i + 1}", raio=0.1)
        texto(sl, x + 0.3, y, cw - 0.6, h, [par(rotulo, 11, CINZA, True, depois=2, espacado=True),
                                           par(valor, 16, TEXTO)], f"Texto apuração {i + 1}",
              ancora=MSO_ANCHOR.MIDDLE)
        x += cw + gap
    forma(sl, MSO_SHAPE.RIGHT_ARROW, L + larguras[0] + 0.15, y + h / 2 - 0.18, gap - 0.3, 0.36, AMBAR,
          "Seta apuração")


def estados_ordem(d):
    sl = d.slide("Ordem de produção: só uma em execução por linha", "MÁQUINA DE ESTADOS · 1 DE 2 · ORDEMPRODUCAO",
                 notas=(
        "Além dos diagramas de classes e de sequência, a entrega final trouxe as máquinas de estado: nove, uma "
        "por classe com ciclo de vida. Esta é a da ordem de produção. Cada transição é um método, com a guarda "
        "verificada no início. A seta vermelha é a tentativa com a guarda falsa: o objeto tem que continuar como "
        "estava. Foi essa pergunta que achou o primeiro defeito: reabrir uma ordem encerrada era recusado, mas a "
        "ordem em execução já tinha sido encerrada."))
    _, _, _, fh = figura(sl, os.path.join(APRESENTACAO, "apr_est_ordem.png"), L, TOPO + 0.05, LARGURA, 3.0,
                         "Máquina de estados OrdemProducao",
                         "Máquina de estados da ordem de produção: Liberada, EmExecucao, Encerrada e Cancelada, com "
                         "as guardas e as tentativas recusadas em vermelho")
    y = TOPO + 0.05 + fh + 0.45
    h = 7.0 - y
    cw = (LARGURA - 2 * 0.3) / 3
    cartoes = ((CARTAO, None, "Como ler", ESCURO,
                [par("evento [guarda] / ação", 16, ESCURO, True, depois=4),
                 par("o método, a condição verificada no início e o que ele altera", 15, TEXTO)]),
               (CARTAO, "seta", "Seta vermelha", ESCURO,
                [par("guarda falsa: o estado não muda e a operação é recusada com 422", 15, TEXTO)]),
               (VERMELHO_CLARO, None, "Defeito corrigido", VERMELHO,
                [par("Reabrir uma ordem encerrada era recusado, mas a ordem em execução já tinha sido encerrada. "
                     "A guarda foi para antes da mudança (teste 40).", 15, TEXTO)]))
    for i, (fundo, extra, rotulo, cor_rotulo, corpo) in enumerate(cartoes):
        x = L + i * (cw + 0.3)
        forma(sl, MSO_SHAPE.ROUNDED_RECTANGLE, x, y, cw, h, fundo, f"Cartão {rotulo}", raio=0.06)
        texto(sl, x + 0.3, y + 0.22, cw - 0.6, 0.3, par(rotulo.upper(), 13, cor_rotulo, True, espacado=True),
              f"Rótulo {rotulo}")
        yc = y + 0.62
        if extra == "seta":
            seta(sl, x + 0.3, yc + 0.15, x + 1.3, yc + 0.15, "Exemplo seta vermelha", tracejada=True,
                 cor_=VERMELHO, espessura=2.25)
            yc += 0.45
        texto(sl, x + 0.3, yc, cw - 0.6, y + h - yc - 0.15, corpo, f"Texto {rotulo}")


def estados_chamado(d):
    sl = d.slide("Chamado: a guarda vem antes da mudança", "MÁQUINA DE ESTADOS · 2 DE 2 · CHAMADOMANUTENCAO",
                 notas=(
        "Esta é a do chamado de manutenção, que nasce da parada classificada no diagrama de sequência. Aberto, em "
        "atendimento e encerrado; o encerramento exige uma intervenção. A seta vermelha em Aberto é o segundo "
        "defeito: a intervenção sem diagnóstico era recusada, mas o chamado já tinha passado a EmAtendimento. As "
        "nove máquinas encontraram três defeitos com a mesma natureza, e os testes 40 a 42 conferem o estado "
        "depois da exceção."))
    _, _, _, fh = figura(sl, os.path.join(APRESENTACAO, "apr_est_chamado.png"), L, TOPO + 0.1, LARGURA, 1.6,
                         "Máquina de estados ChamadoManutencao",
                         "Máquina de estados do chamado de manutenção: Aberto, EmAtendimento e Encerrado, com as "
                         "guardas e as tentativas recusadas em vermelho")
    y0 = TOPO + 0.1 + fh + 0.6
    for i, (num, rotulo) in enumerate((("9", "máquinas de estado, uma por classe com ciclo de vida"),
                                       ("3", "defeitos encontrados e corrigidos"))):
        y = y0 + i * 1.25
        texto(sl, L, y - 0.1, 0.9, 1.0, par(num, 54, ESCURO, True), f"Número {num}")
        texto(sl, L + 0.9, y, 2.9, 0.85, par(rotulo, 15, TEXTO), f"Rótulo {num}", ancora=MSO_ANCHOR.MIDDLE)
    xd = 4.6
    wd = R - xd
    defeitos = (("Ordem", "reabrir uma encerrada derrubava a ordem em execução", "teste 40"),
                ("Chamado", "intervenção sem diagnóstico já o punha em atendimento", "teste 41"),
                ("Notificação", "falha depois da entrega a devolvia para Falha", "teste 42"))
    for i, (classe, sintoma, teste) in enumerate(defeitos):
        y = y0 + i * 0.68
        circulo(sl, xd, y, 0.45, str(i + 1), f"Número defeito {i + 1}", tam=15)
        texto(sl, xd + 0.65, y, wd - 0.65, 0.45, par([
            (f"{classe}: ", {"negrito": True, "cor": ESCURO}), (f"{sintoma} ", {}),
            (f"({teste})", {"cor": CINZA})], 16, TEXTO), f"Defeito {i + 1}", ancora=MSO_ANCHOR.MIDDLE)
    yl = y0 + 3 * 0.68 + 0.15
    forma(sl, MSO_SHAPE.ROUNDED_RECTANGLE, xd, yl, wd, 0.8, AMBAR_CLARO, "Cartão lição", raio=0.12)
    texto(sl, xd + 0.25, yl, wd - 0.5, 0.8, par([
        ("Lição: ", {"negrito": True}),
        ("o teste confere a exceção e também o estado dos objetos depois dela.", {})], 16, TEXTO),
        "Lição", ancora=MSO_ANCHOR.MIDDLE)


def conclusao(d):
    sl = d.slide("Do requisito ao teste, sem perder o histórico", "CONCLUSÃO", escuro=True, notas=(
        "Para concluir: os 18 casos de uso funcionam por tela e por API, os 42 testes passam, o build sai sem "
        "avisos e são 43 diagramas UML. Três ideias ficam: cada requisito está ligado ao código e ao teste; nada é "
        "apagado, porque tudo muda por nova versão; e os diagramas não só guiaram o código, também o revisaram, "
        "achando três defeitos. Os próximos passos são autenticação real, integração com o ERP e um agendador para "
        "as paradas prolongadas. Obrigado; fico à disposição para perguntas."))
    tw = (LARGURA - 3 * 0.3) / 4
    for i, (num, rotulo) in enumerate((("18/18", "casos de uso com tela e API"), ("42/42", "testes aprovados"),
                                       ("0", "avisos no build"), ("43", "diagramas UML"))):
        x = L + i * (tw + 0.3)
        forma(sl, MSO_SHAPE.ROUNDED_RECTANGLE, x, TOPO, tw, 1.55, CARTAO_ESCURO, f"Indicador {rotulo}")
        texto(sl, x + 0.25, TOPO + 0.12, tw - 0.5, 0.8, par(num, 40, AMBAR, True), f"Número {rotulo}")
        texto(sl, x + 0.25, TOPO + 0.95, tw - 0.5, 0.45, par(rotulo, 14, AZUL_CLARO), f"Rótulo {rotulo}")
    ideias = (("Requisito rastreado até o teste",
               "Cada requisito liga caso de uso, classe, método, tela e API; 22 dos 23 têm teste próprio"),
              ("Nada é apagado",
               "Períodos, apontamentos e apurações mudam por nova versão, gravada em CSV"),
              ("Diagramas que revisam o código",
               "As máquinas de estado acharam 3 defeitos que os testes não pegavam"))
    cw = (LARGURA - 2 * 0.4) / 3
    for i, (titulo, corpo) in enumerate(ideias):
        x = L + i * (cw + 0.4)
        circulo(sl, x, 3.75, 0.5, str(i + 1), f"Número ideia {i + 1}", tam=16)
        texto(sl, x + 0.7, 3.77, cw - 0.7, 1.6, [par(titulo, 17, BRANCO, True, depois=4),
                                                 par(corpo, 15, AZUL_CLARO)], f"Ideia {i + 1}")
    texto(sl, L, 5.75, LARGURA, 0.4, par([
        ("Próximos passos: ", {"negrito": True, "cor": AMBAR}),
        ("autenticação real · integração com o ERP · agendador para avisar paradas prolongadas", {})], 15,
        AZUL_CLARO), "Próximos passos")
    texto(sl, L, 6.35, 8.0, 0.55, par("Obrigado. Perguntas?", 24, AMBAR, True), "Encerramento")


def gerar(saida):
    d = Deck()
    for montar in (capa, objetivo, funcionamento_fluxo, funcionamento_perfis, classes_dominio, classes_camadas,
                   sequencia_coleta, sequencia_parada, sequencia_correcao, estados_ordem, estados_chamado,
                   conclusao):
        montar(d)
    assert len(d.prs.slides) == TOTAL_SLIDES
    d.salvar(saida)
    print(f"{saida}: {len(d.prs.slides)} slides")


if __name__ == "__main__":
    gerar(sys.argv[1] if len(sys.argv) > 1 else os.path.join(BASE, "Andre_Mesquita_PB_TP5_apresentacao.pptx"))
