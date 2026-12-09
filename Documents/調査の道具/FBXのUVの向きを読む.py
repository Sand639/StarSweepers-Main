# FBX（バイナリ）の中身を読んで、マテリアルごとに「画像の U・V が、モデルのどの軸の向きに貼られているか」を出す道具。
# Unity が無いPCでも、模様を流す向き（U か V か）や、模様1回分が何メートルかを調べられる（2026/12/9・Claude Code）。
#
# 使い方：python3 -I FBXのUVの向きを読む.py <FBXファイル> [<FBXファイル> ...]
# 出力：マテリアルの番号ごとに、頂点の X・Y・Z（FBX の単位。いまのモデルは cm）と U・V の範囲、強く連動している軸（U ~ Z 1.0 など）。
# 注意：
# - マテリアルの番号（mat 0, mat 1）は、最後に出す materials の並びと一致するとは限らない。面の形（ベルトの上面は平らな四角など）で見分ける
# - 上面と下面が逆向きに貼られていると、連動の数字が打ち消し合って出ないことがある。そのときは面ごとの頂点を出して確かめる
#   （2026/12/9 はこれで最初に読み違えた。ベルトの流れる向きは U ではなく V だった）
# - Unity は FBX を読み込むときに X の向きを反転する
import struct, zlib, sys
def read(path):
    d=open(path,'rb').read(); assert d[:20]==b'Kaydara FBX Binary  '
    ver=struct.unpack('<I',d[23:27])[0]; big=ver>=7500
    def node(o):
        if big: end,np,pl=struct.unpack('<QQQ',d[o:o+24]); o+=24
        else: end,np,pl=struct.unpack('<III',d[o:o+12]); o+=12
        if end==0: return None,o
        nl=d[o]; name=d[o+1:o+1+nl].decode(); o+=1+nl
        props=[]
        for _ in range(np):
            t=chr(d[o]); o+=1
            if t in 'YCILFD':
                f={'Y':'<h','C':'<?','I':'<i','L':'<q','F':'<f','D':'<d'}[t]; s=struct.calcsize(f)
                props.append(struct.unpack(f,d[o:o+s])[0]); o+=s
            elif t in 'fdlib':
                n,enc,cl=struct.unpack('<III',d[o:o+12]); o+=12; raw=d[o:o+cl]; o+=cl
                if enc: raw=zlib.decompress(raw)
                f={'f':'f','d':'d','l':'q','i':'i','b':'?'}[t]; props.append(list(struct.unpack('<%d%s'%(n,f),raw)))
            elif t in 'SR':
                n=struct.unpack('<I',d[o:o+4])[0]; o+=4; props.append(d[o:o+n]); o+=n
        kids=[]
        while o<end:
            k,o=node(o)
            if k is None: break
            kids.append(k)
        return (name,props,kids),end
    o=27; out=[]
    while True:
        n,o=node(o)
        if n is None: break
        out.append(n)
    return out
def find(n,name):
    for k in n[2]:
        if k[0]==name: yield k
for path in sys.argv[1:]:
    top=read(path); objs=[n for n in top if n[0]=='Objects'][0]
    print('==',path.split('/')[-1])
    for g in find(objs,'Geometry'):
        V=[k for k in g[2] if k[0]=='Vertices'][0][1][0]
        P=[k for k in g[2] if k[0]=='PolygonVertexIndex'][0][1][0]
        uvl=[k for k in g[2] if k[0]=='LayerElementUV'][0]
        uv=[k for k in uvl[2] if k[0]=='UV'][0][1][0]; uvi=[k for k in uvl[2] if k[0]=='UVIndex']
        uvi=uvi[0][1][0] if uvi else list(range(len(P)))
        ml=[k for k in g[2] if k[0]=='LayerElementMaterial'][0]
        mats=[k for k in ml[2] if k[0]=='Materials'][0][1][0]
        # per polygon
        polys=[];cur=[]
        for i,v in enumerate(P):
            cur.append(i)
            if v<0: polys.append(cur);cur=[]
        stats={}
        for pi,poly in enumerate(polys):
            m=mats[pi] if len(mats)>1 else mats[0]
            for i in poly:
                vi=P[i] if P[i]>=0 else ~P[i]
                x,y,z=V[3*vi:3*vi+3]; u,w=uv[2*uvi[i]:2*uvi[i]+2]
                stats.setdefault(m,[]).append((x,y,z,u,w))
        for m,pts in stats.items():
            r=lambda j:(round(min(p[j] for p in pts),3),round(max(p[j] for p in pts),3))
            print(' mat',m,'n',len(pts),'X',r(0),'Y',r(1),'Z',r(2),'U',r(3),'V',r(4))
            # correlation of U,V with X,Z
            import statistics as s
            for a,an in ((3,'U'),(4,'V')):
                for b,bn in ((0,'X'),(1,'Y'),(2,'Z')):
                    xs=[p[b] for p in pts]; ys=[p[a] for p in pts]
                    try: c=s.correlation(xs,ys)
                    except Exception: c=0
                    if abs(c)>0.5: print('   ',an,'~',bn,round(c,2))
    mo=[k for k in find(objs,'Material')]
    print(' materials',[k[1][1].split(b'\x00')[0].decode() for k in mo])
