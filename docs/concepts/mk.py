import math, subprocess, os
W,H=540,1080
coins=[(335,522),(335,688),(335,768),(305,814),(250,860),(220,906),(335,1052)]
def hdr(defs): return f'<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}" viewBox="0 0 {W} {H}"><defs>{defs}</defs>'
def hud(c="#fff",ink="#1a1f4d",style="plain"):
    s=f'<text x="270" y="82" font-family="Baloo 2,Arial Rounded MT Bold,Arial" font-weight="800" font-size="64" text-anchor="middle" fill="{c}" {"stroke=%s stroke-width=8 paint-order=stroke"%chr(34)+ink+chr(34) if style=="ink" else ""}>75</text>'
    s+=f'<text x="270" y="116" font-family="Arial" font-weight="700" font-size="16" letter-spacing="4" text-anchor="middle" fill="{c}" opacity=".85">METERS</text>'
    return s
# ---------------------------------------------------------------- A: Paper Diorama
def A():
    d='''<linearGradient id="sk" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#6FB7C9"/><stop offset="1" stop-color="#F6E7C8"/></linearGradient>
<filter id="sh" x="-20%" y="-20%" width="140%" height="160%"><feDropShadow dx="0" dy="7" stdDeviation="5" flood-color="#2b2a44" flood-opacity=".38"/></filter>
<filter id="sh2"><feDropShadow dx="0" dy="3" stdDeviation="2.5" flood-color="#2b2a44" flood-opacity=".35"/></filter>
<filter id="pp"><feTurbulence type="fractalNoise" baseFrequency=".9" numOctaves="2" seed="4"/><feColorMatrix values="0 0 0 0 0  0 0 0 0 0  0 0 0 0 0  0 0 0 .09 0"/></filter>
<radialGradient id="bl" cx=".35" cy=".3" r=".8"><stop offset="0" stop-color="#FF9A7A"/><stop offset="1" stop-color="#D9482F"/></radialGradient>'''
    s=hdr(d)+f'<rect width="{W}" height="{H}" fill="url(#sk)"/>'
    # layered paper hills/clouds far->near
    for i,(y,col,amp) in enumerate([(230,"#9ACFD6",30),(420,"#B8DDD3",36),(640,"#E8E2C0",30),(860,"#F3D9A8",34)]):
        pts=f"M0 {y} "+" ".join(f"Q{x+45} {y-amp*(1 if (x//90)%2==0 else -1)} {x+90} {y}" for x in range(0,W,90))+f" L{W} {H} L0 {H}Z"
        s+=f'<path d="{pts}" fill="{col}" filter="url(#sh)" opacity="{.55+i*.0}"/>'
    # paper clouds
    for x,y,sc in [(90,300,1),(430,580,.8),(150,760,.7)]:
        s+=f'<g transform="translate({x} {y}) scale({sc})" filter="url(#sh2)"><path d="M-70 20 q-4 -38 34 -38 q10 -34 52 -20 q38 -12 46 22 q26 6 20 36 h-146z" fill="#FFFDF5"/></g>'
    def slab(x,y,w,flip=1):
        r=f'<g filter="url(#sh)"><rect x="{x}" y="{y+14}" width="{w}" height="70" rx="10" fill="#F4E4C1"/>'
        r+=f'<rect x="{x}" y="{y+14}" width="{w}" height="70" rx="10" fill="none" stroke="#D9BF8E" stroke-width="2" stroke-dasharray="2 7" transform="translate(0 -0)"/>'
        r+=f'<path d="M{x} {y+36} h{w}" stroke="#E6CFA0" stroke-width="3"/>'
        # scalloped green card on top
        sc="".join(f"a12 12 0 0 0 24 0 " for _ in range(int(w//24)+1))
        r+=f'<path d="M{x} {y-2} h{w} v18 h-{w}z" fill="#5CB85C"/>'
        r+=f'<path d="M{x} {y+16} "+"" fill="none"/>'
        r+=f'<path d="M{x} {y+16} '+"".join(f"q6 12 12 0 " for _ in range(int(w//12)))+f'" fill="none" stroke="#5CB85C" stroke-width="12"/>'
        r+=f'<rect x="{x}" y="{y-2}" width="{w}" height="6" fill="#86D67A"/></g>'
        return r
    s+=slab(-10,410,190)+slab(380,410,170)+slab(-20,940,100)+slab(380,940,180)
    # coins: punched medallions
    for x,y in coins:
        s+=f'<g filter="url(#sh2)"><circle cx="{x}" cy="{y}" r="18" fill="#FFC93C"/><circle cx="{x}" cy="{y}" r="12.5" fill="none" stroke="#E79A12" stroke-width="3"/><path d="M{x-4} {y-8} l4 -2 v18" stroke="#E79A12" stroke-width="3.5" fill="none" stroke-linecap="round"/></g>'
    # trail + ball
    s+='<path d="M335 330 L350 420 L322 420Z" fill="#FFFDF5" opacity=".7"/>'
    s+='<g filter="url(#sh)"><circle cx="335" cy="445" r="34" fill="url(#bl)"/><path d="M308 440 q27 14 54 -8" stroke="#FFF7EA" stroke-width="9" fill="none" stroke-linecap="round"/></g>'
    s+=f'<rect width="{W}" height="{H}" filter="url(#pp)"/>'
    s+=hud("#FFFDF5")
    s+=f'<g filter="url(#sh2)"><rect x="396" y="28" width="118" height="46" rx="23" fill="#FFFDF5"/><circle cx="420" cy="51" r="14" fill="#FFC93C"/><text x="490" y="62" font-family="Arial" font-weight="800" font-size="26" text-anchor="end" fill="#3b3a5a">51</text></g>'
    s+=f'<g filter="url(#sh2)"><circle cx="48" cy="52" r="26" fill="#FFFDF5"/><rect x="39" y="40" width="7" height="24" rx="2" fill="#3b3a5a"/><rect x="52" y="40" width="7" height="24" rx="2" fill="#3b3a5a"/></g>'
    return s+'</svg>'
# ---------------------------------------------------------------- B: Clay Toybox
def B():
    d='''<linearGradient id="sk" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#4C6FE0"/><stop offset=".55" stop-color="#8FA8F5"/><stop offset="1" stop-color="#FFC6A8"/></linearGradient>
<filter id="blur"><feGaussianBlur stdDeviation="10"/></filter><filter id="b3"><feGaussianBlur stdDeviation="3"/></filter>
<radialGradient id="bl" cx=".33" cy=".28" r=".85"><stop offset="0" stop-color="#FFB49C"/><stop offset=".5" stop-color="#F2593F"/><stop offset="1" stop-color="#A52A3C"/></radialGradient>
<radialGradient id="co" cx=".35" cy=".3" r=".8"><stop offset="0" stop-color="#FFE98A"/><stop offset=".6" stop-color="#FFB41F"/><stop offset="1" stop-color="#D9780A"/></radialGradient>
<linearGradient id="gr" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#8BE05A"/><stop offset="1" stop-color="#3FA83C"/></linearGradient>
<linearGradient id="st" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#F6B98A"/><stop offset="1" stop-color="#C97A5A"/></linearGradient>'''
    s=hdr(d)+f'<rect width="{W}" height="{H}" fill="url(#sk)"/>'
    for x,y,r,c in [(60,260,120,"#7A93EE"),(470,520,150,"#B7A5F0"),(120,820,140,"#FFB89A")]:
        s+=f'<circle cx="{x}" cy="{y}" r="{r}" fill="{c}" opacity=".45" filter="url(#blur)"/>'
    # floating clay islands (soft, desaturated for depth)
    for x,y,sc in [(500,230,1),(30,640,.9)]:
        s+=f'<g transform="translate({x} {y}) scale({sc})" opacity=".85"><ellipse cx="0" cy="0" rx="70" ry="24" fill="#8FD07A"/><path d="M-70 0 Q0 110 70 0Z" fill="#B58BC8"/></g>'
    def slab(x,y,w):
        r=f'<ellipse cx="{x+w/2}" cy="{y+96}" rx="{w/2}" ry="12" fill="#1c2260" opacity=".3" filter="url(#b3)"/>'
        r+=f'<rect x="{x}" y="{y+12}" width="{w}" height="80" rx="30" fill="url(#st)"/>'
        r+=f'<rect x="{x}" y="{y+52}" width="{w}" height="40" rx="26" fill="#8A4A3A" opacity=".22"/>'  # AO band
        r+=f'<rect x="{x-6}" y="{y-4}" width="{w+12}" height="38" rx="19" fill="url(#gr)"/>'
        r+=f'<rect x="{x+8}" y="{y+1}" width="{w-10}" height="9" rx="5" fill="#C5F59A" opacity=".8"/>'
        for i in range(int(w//34)):
            r+=f'<ellipse cx="{x+22+i*34}" cy="{y+66}" rx="7" ry="5" fill="#fff" opacity=".12"/>'
        return r
    s+=slab(-24,410,200)+slab(386,410,170)+slab(-30,950,120)+slab(386,950,180)
    for x,y in coins:
        s+=f'<ellipse cx="{x}" cy="{y+22}" rx="14" ry="4" fill="#1c2260" opacity=".25" filter="url(#b3)"/><circle cx="{x}" cy="{y}" r="19" fill="url(#co)"/><ellipse cx="{x-6}" cy="{y-8}" rx="6" ry="4" fill="#fff" opacity=".8"/>'
    s+='<path d="M335 340 Q342 400 352 420 L318 420 Q328 400 335 340Z" fill="#FFD9C8" opacity=".6"/>'
    s+='<ellipse cx="335" cy="492" rx="26" ry="6" fill="#1c2260" opacity=".25" filter="url(#b3)"/>'
    s+='<circle cx="335" cy="445" r="35" fill="url(#bl)"/><path d="M306 446 q28 16 58 -10" stroke="#FFF1E4" stroke-width="10" fill="none" stroke-linecap="round" opacity=".95"/><ellipse cx="321" cy="430" rx="9" ry="6" fill="#fff" opacity=".85" transform="rotate(-30 321 430)"/>'
    s+=hud("#fff","#223",)
    s+='<rect x="396" y="28" width="118" height="46" rx="23" fill="#2A3380" opacity=".85"/><circle cx="420" cy="51" r="14" fill="url(#co)"/><text x="490" y="62" font-family="Arial" font-weight="800" font-size="26" text-anchor="end" fill="#fff">51</text>'
    s+='<circle cx="48" cy="52" r="26" fill="#2A3380" opacity=".85"/><rect x="39" y="40" width="7" height="24" rx="3" fill="#fff"/><rect x="52" y="40" width="7" height="24" rx="3" fill="#fff"/>'
    return s+'</svg>'
# ---------------------------------------------------------------- C: Ink & Gouache cel
def C():
    ink="#1B1E3C"
    d='''<linearGradient id="sk" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#2F6FD6"/><stop offset="1" stop-color="#7EC4EE"/></linearGradient>
<pattern id="dots" width="9" height="9" patternUnits="userSpaceOnUse" patternTransform="rotate(30)"><circle cx="4.5" cy="4.5" r="1.8" fill="#1B1E3C" opacity=".28"/></pattern>
<pattern id="hatch" width="8" height="8" patternUnits="userSpaceOnUse" patternTransform="rotate(-35)"><path d="M0 0 V8" stroke="#1B1E3C" stroke-width="1.6" opacity=".22"/></pattern>'''
    s=hdr(d)+f'<rect width="{W}" height="{H}" fill="url(#sk)"/>'
    s+=f'<rect y="560" width="{W}" height="520" fill="url(#dots)" opacity=".5"/>'
    # brushy clouds with outline
    for x,y,sc in [(120,300,1.1),(440,640,.9),(160,820,.8)]:
        s+=f'<g transform="translate({x} {y}) scale({sc})" stroke="{ink}" stroke-width="4" stroke-linejoin="round"><path d="M-80 24 q-6 -44 40 -44 q14 -38 60 -22 q44 -12 52 26 q30 6 22 40 h-174z" fill="#FFF4DC"/><path d="M-60 24 q60 -14 150 0 v20 h-150z" fill="#F2C99A" opacity=".5" stroke="none"/></g>'
    # background islands with outline (muted)
    s+=f'<g stroke="{ink}" stroke-width="3.5" stroke-linejoin="round" opacity=".92"><path d="M470 200 h100 l-20 70 q-30 40 -60 0z" fill="#8E7CC8"/><path d="M470 200 h100 v14 h-100z" fill="#5AB868"/></g>'
    def slab(x,y,w):
        r=f'<g stroke="{ink}" stroke-width="5" stroke-linejoin="round">'
        r+=f'<rect x="{x}" y="{y+10}" width="{w}" height="84" rx="12" fill="#E9B676"/>'
        r+=f'<path d="M{x+4} {y+56} H{x+w-4} V{y+90} Q{x+w-4} {y+92} {x+w-10} {y+92} H{x+10} Q{x+4} {y+92} {x+4} {y+86}Z" fill="#C98B52" stroke="none"/>'
        r+=f'<rect x="{x}" y="{y+10}" width="{w}" height="84" rx="12" fill="url(#hatch)" stroke="none"/>'
        # brick lines
        for i in range(int(w//46)): r+=f'<path d="M{x+30+i*46} {y+24} v22 M{x+8+i*46} {y+60} v24" stroke="{ink}" stroke-width="3" opacity=".55"/>'
        r+=f'<path d="M{x-6} {y-6} h{w+12} v34 h-{w+12}z" fill="#58C25A" rx="10"/>'
        r+=f'<path d="M{x-6} {y+28} '+"".join(f"q9 16 18 0 " for _ in range(int((w+12)//18)))+f'" fill="#58C25A"/>'
        r+=f'<rect x="{x-2}" y="{y-2}" width="{w+4}" height="10" fill="#9BEF7A" stroke="none"/></g>'
        return r
    s+=slab(-14,410,200)+slab(386,410,170)+slab(-20,946,110)+slab(380,946,190)
    for x,y in coins:
        s+=f'<g stroke="{ink}" stroke-width="4"><circle cx="{x}" cy="{y}" r="19" fill="#FFCB2E"/><path d="M{x} {y-19} a19 19 0 0 1 0 38z" fill="#F0A21A" stroke="none"/><circle cx="{x}" cy="{y}" r="19" fill="none"/><circle cx="{x}" cy="{y}" r="11" fill="none" stroke="#FFF1A8" stroke-width="3"/></g><path d="M{x-9} {y-9} l4 -2" stroke="#fff" stroke-width="3" stroke-linecap="round"/>'
    s+=f'<path d="M335 330 L352 420 L320 420Z" fill="#fff" opacity=".55" stroke="{ink}" stroke-width="2.5"/>'
    s+=f'<g stroke="{ink}" stroke-width="5.5"><circle cx="335" cy="445" r="35" fill="#FF6B52"/><path d="M335 410 a35 35 0 0 1 0 70 a50 50 0 0 0 -18 -70z" fill="#D8412F" stroke="none"/><circle cx="335" cy="445" r="35" fill="none"/><path d="M306 446 q28 16 58 -10" stroke="#FFF6EA" stroke-width="10" fill="none" stroke-linecap="round"/></g><circle cx="322" cy="430" r="5" fill="#fff"/>'
    s+=hud("#fff",ink,"ink")
    s+=f'<g stroke="{ink}" stroke-width="4"><rect x="396" y="28" width="118" height="46" rx="23" fill="#FFF4DC"/><circle cx="420" cy="51" r="14" fill="#FFCB2E"/></g><text x="490" y="62" font-family="Arial" font-weight="800" font-size="26" text-anchor="end" fill="{ink}">51</text>'
    s+=f'<g stroke="{ink}" stroke-width="4"><circle cx="48" cy="52" r="26" fill="#FFF4DC"/></g><rect x="39" y="40" width="7" height="24" rx="2" fill="{ink}"/><rect x="52" y="40" width="7" height="24" rx="2" fill="{ink}"/>'
    return s+'</svg>'
E="/c/Program Files (x86)/Microsoft/Edge/Application/msedge.exe"
for n,f in (("A_paper",A),("B_clay",B),("C_ink",C)):
    open(f"{n}.svg","w",encoding="utf-8").write(f())
    open(f"{n}.html","w").write(f'<html><body style="margin:0">{open(n+".svg",encoding="utf-8").read()}</body></html>')
    subprocess.run([E.replace("/c/","C:/"),"--headless=new","--disable-gpu","--hide-scrollbars",f"--window-size={W},{H}",f"--screenshot={os.path.abspath(n)}_mock.png","file:///"+os.path.abspath(n+".html").replace("\\","/")],capture_output=True)
from PIL import Image, ImageDraw
ims=[Image.open("before_gameplay.png").convert("RGB").resize((W,H))]+[Image.open(f"{n}_mock.png").convert("RGB") for n in ("A_paper","B_clay","C_ink")]
sheet=Image.new("RGB",(W*4+50,H+60),(24,26,40)); d=ImageDraw.Draw(sheet)
for i,(im,t) in enumerate(zip(ims,["NOW (current build)","A  Paper Diorama","B  Clay Toybox","C  Ink & Gouache"])):
    sheet.paste(im,(10+i*(W+10),50)); d.text((20+i*(W+10),18),t,fill=(255,255,255))
sheet.save("concepts_sheet.png"); print(sheet.size)
