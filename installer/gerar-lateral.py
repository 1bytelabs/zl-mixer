"""COPIA do modelo em Marca_ZL/Padrao_Instalador/modelo/gerar.py, adaptada ao projeto do ZL Mixer:
lê a logo de ../Resources (cópia local) e grava side_pt.bmp aqui ao lado. Só gera o ZL Mixer.
Uso:  python -I gerar-lateral.py 0.1.11      (precisa do Pillow)
Original: Gera a lateral do instalador (BMP) e as telas em SVG de cada programa ZL.
Uso:  python -I gerar.py                 (todos os programas)
      python -I gerar.py "ZL Mixer" 1.2.0  (um programa, com a versão dele)
Precisa do Pillow. As logos vêm de D:\\Claude_Workspace\\Marca_ZL (só leitura)."""
import os, re, sys
from PIL import Image, ImageDraw, ImageFont, ImageFilter

AQUI = os.path.dirname(os.path.abspath(__file__))
RES = os.path.join(os.path.dirname(AQUI), "Resources")
W, H, K = 220, 430, 2

# nome: (arquivo da logo sem extensão, frase em 2 linhas, versão de exemplo, cores fixas ou None)
PROGRAMAS = {
    "ZL Cut": ("ZL-Cut-ZC", ("Editor de vídeo leve,", "direto e rápido."), "2.41.0",
               ((141, 99, 245), (74, 39, 184), (29, 20, 69))),
    "ZL Mixer": ("ZL-Mixer-ZM", ("Mixer de áudio leve,", "um volume por programa."), "0.1.11", None),
    "ZL Overlay": ("ZL-Overlay-ZO", ("Frase do programa", "em duas linhas."), "1.0.0", None),
    "ZL Play": ("ZL-Play-ZP", ("Frase do programa", "em duas linhas."), "1.0.0", None),
    "ZL Transmitter": ("ZL-Transmitter-ZT", ("Frase do programa", "em duas linhas."), "1.0.0", None),
}

def mistura(a, b, t):
    return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(3))

def cores_da_logo(svg):
    achadas = re.findall(r'stop-color="#([0-9a-fA-F]{6})"', svg)
    c1, c2 = [tuple(int(h[i:i + 2], 16) for i in (0, 2, 4)) for h in achadas[:2]]
    return (mistura(c1, (255, 255, 255), .12), mistura(c2, (0, 0, 0), .05), mistura(c2, (0, 0, 0), .68))

def lateral_bmp(nome, logo_png, frase, versao, cores, destino):
    fonte = lambda n, s: ImageFont.truetype(os.path.join(r"C:\Windows\Fonts", n), s)
    paradas = list(zip((0.0, 0.55, 1.0), cores))
    def cor(t):
        for (a, c1), (b, c2) in zip(paradas, paradas[1:]):
            if t <= b:
                return mistura(c1, c2, (t - a) / (b - a))
        return paradas[-1][1]
    fundo = Image.new("RGB", (W, H))
    px = fundo.load()
    for y in range(H):
        for x in range(W):
            px[x, y] = cor(min(1.0, (((x - W * .2) / (W * 1.3)) ** 2 + (y / (H * .9)) ** 2) ** .5))
    im = fundo.resize((W * K, H * K), Image.BICUBIC).convert("RGBA")
    logo = Image.open(logo_png).convert("RGBA").resize((104 * K, 104 * K), Image.LANCZOS)
    sombra = Image.new("RGBA", im.size, (0, 0, 0, 0))
    sombra.paste((0, 0, 0, 140), ((im.width - logo.width) // 2, 118 * K), logo.split()[3])
    im = Image.alpha_composite(im, sombra.filter(ImageFilter.GaussianBlur(10 * K)))
    im.alpha_composite(logo, ((im.width - logo.width) // 2, 108 * K))
    d = ImageDraw.Draw(im)
    def meio(t, f, y, c):
        d.text(((im.width - d.textlength(t, font=f)) / 2, y), t, font=f, fill=c)
    meio(nome, fonte("seguibl.ttf", 24 * K), 224 * K, (255, 255, 255))
    for i, t in enumerate(frase):
        meio(t, fonte("segoeui.ttf", 12 * K), (264 + i * 18) * K, (222, 216, 255))
    meio(f"1Byte Labs · versão {versao}", fonte("segoeui.ttf", 11 * K), 340 * K, (190, 180, 235))
    im.convert("RGB").save(destino, "BMP")

def embutir(svg, prefixo, x, y, lado):
    """coloca a logo dentro da tela, com nomes internos próprios para não misturar"""
    caixa = re.search(r'viewBox="([^"]+)"', svg).group(1)
    miolo = svg[svg.index(">", svg.index("<svg")) + 1:svg.rindex("</svg>")]
    miolo = re.sub(r"<title.*?</title>", "", miolo, flags=re.S)
    miolo = re.sub(r'id="([^"]+)"', lambda m: f'id="{prefixo}{m.group(1)}"', miolo)
    miolo = re.sub(r"url\(#([^)]+)\)", lambda m: f"url(#{prefixo}{m.group(1)})", miolo)
    return f'<svg x="{x}" y="{y}" width="{lado}" height="{lado}" viewBox="{caixa}">{miolo}</svg>'

def texto(x, y, t, tam=12, cor="#ffffff", peso=400, meio=False, mono=False):
    fam = "Consolas, monospace" if mono else "'Segoe UI', sans-serif"
    anc = ' text-anchor="middle"' if meio else ""
    t = t.replace("&", "&amp;").replace("<", "&lt;")
    return f'<text x="{x}" y="{y}" font-family="{fam}" font-size="{tam}" font-weight="{peso}" fill="{cor}"{anc}>{t}</text>'

def caixa(x, y, w, h, fundo, borda="none", r=4):
    return f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="{r}" fill="{fundo}" stroke="{borda}"/>'

def tela(nome, svg_logo, frase, versao, cores, miolo, botoes):
    hexa = ["#%02x%02x%02x" % c for c in cores]
    s = ['<svg xmlns="http://www.w3.org/2000/svg" width="680" height="462" viewBox="0 0 680 462">',
         f'<defs><radialGradient id="lat" gradientUnits="userSpaceOnUse" cx="0" cy="0" r="1" gradientTransform="translate(44 32) scale(286 387)">'
         f'<stop offset="0" stop-color="{hexa[0]}"/><stop offset=".55" stop-color="{hexa[1]}"/><stop offset="1" stop-color="{hexa[2]}"/></radialGradient>'
         '<filter id="som" x="-40%" y="-40%" width="180%" height="190%"><feDropShadow dx="0" dy="10" stdDeviation="9" flood-opacity=".5"/></filter></defs>',
         caixa(0, 0, 680, 462, "#2b2b2b", r=8),
         caixa(0, 0, 680, 32, "#202020", r=8), '<rect y="24" width="680" height="8" fill="#202020"/>',
         embutir(svg_logo, "t", 8, 8, 16), texto(30, 21, f"{nome} versão {versao} - Instalador"),
         texto(575, 21, "—", 12, "#cccccc"), texto(658, 21, "✕", 12, "#cccccc"),
         '<rect y="32" width="220" height="430" fill="url(#lat)"/>',
         '<g filter="url(#som)">' + embutir(svg_logo, "l", 58, 140, 104) + "</g>",
         texto(110, 279, nome, 24, peso=900, meio=True)]
    s += [texto(110, 309 + i * 18, t, 12, "#ded8ff", meio=True) for i, t in enumerate(frase)]
    s.append(texto(110, 383, f"1Byte Labs · versão {versao}", 11, "#beb4eb", meio=True))
    s += miolo
    for rotulo, x, ativo in botoes:
        s += [caixa(x, 429, 75, 23, "#37474f" if ativo else "#333333", "#4cc2ff" if ativo else "#454545"),
              texto(x + 37, 445, rotulo, meio=True)]
    s.append("</svg>")
    return "\n".join(s)

def telas(nome, versao):
    base = 246  # início da área da direita
    inicio = [texto(base, 79, "Vamos instalar", 21, peso=700), texto(base, 103, "Gratuito. Leva menos de um minuto."),
              texto(base, 145, "Instalar em"), caixa(base, 153, 304, 23, "#1f1f1f", "#4cc2ff"),
              texto(base + 6, 169, f"C:\\Program Files\\{nome}"), caixa(558, 151, 96, 27, "#333333", "#454545"),
              texto(606, 169, "Procurar...", meio=True)]
    for y, t in ((200, "Criar atalho na Área de Trabalho"), (228, f"Abrir os arquivos do {nome} com o {nome}")):
        inicio += [caixa(base, y, 14, 14, "#4cc2ff", r=3), texto(base + 2, y + 11, "✓", 11, "#000000", 700),
                   texto(base + 20, y + 12, t)]
    inicio.append(texto(base, 397, "Ocupa cerca de 150 MB"))
    arquivos = [f"{nome.replace(' ', '')}.exe", "THIRD_PARTY_NOTICES.md"] + [f"recursos\\arquivo-{i:02d}.dll" for i in range(1, 17)]
    instalando = [texto(base, 79, "Instalando…", 21, peso=700), texto(base, 103, "62%"),
                  caixa(base, 118, 408, 10, "#2f2f2f", "#444444", 2), caixa(base, 118, 253, 10, "#4cc2ff", r=2),
                  caixa(base, 144, 408, 263, "#1f1f1f", "#444444")]
    instalando += [texto(base + 6, 158 + i * 13, a, 11, "#e8e8e8", mono=True) for i, a in enumerate(arquivos)]
    pronto = [texto(base, 161, f"{nome} instalado", 19, peso=700), texto(base, 195, "Já está no Menu Iniciar e na Área de Trabalho."),
              caixa(base, 244, 408, 40, "#373737", "#454545"), texto(450, 269, f"Abrir o {nome}", 12, peso=700, meio=True)]
    return (("01-inicio", inicio, (("Instalar", 510, True), ("Cancelar", 595, False))),
            ("02-instalando", instalando, (("Cancelar", 595, False),)),
            ("03-pronto", pronto, (("Concluir", 510, True),)))

def gerar(nome, versao=None):
    arq, frase, exemplo, fixas = PROGRAMAS[nome]
    versao = versao or exemplo
    svg = open(os.path.join(RES, "ZL-Mixer-ZM.svg"), encoding="utf-8-sig").read()
    cores = fixas or cores_da_logo(svg)
    lateral_bmp(nome, os.path.join(RES, "ZL-Mixer-ZM.png"), frase, versao, cores, os.path.join(AQUI, "side_pt.bmp"))
    print("ok", nome, versao)

if __name__ == "__main__":
    gerar("ZL Mixer", sys.argv[1] if len(sys.argv) > 1 else None)
