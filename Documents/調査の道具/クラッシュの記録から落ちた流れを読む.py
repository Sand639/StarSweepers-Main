# 【道具の控え・2026/12/12】ビルドした exe が落ちたときの記録（crash.dmp）から、
# 「どの流れ（スレッド）で・どの番地で落ちたか」と、読み込んでいた描画まわりの部品（UnityPlayer・D3D12・GPU のドライバー）を出す。
# デバッガーが無い PC でも、Python だけで動く（追加のライブラリは要らない）。
# 使い方：python クラッシュの記録から落ちた流れを読む.py "C:/Users/<名前>/AppData/Local/Temp/DefaultCompany/StarSweepers/Crashes/Crash_～/crash.dmp"
# 落ちた流れの名前が UnityGfxDeviceWorker なら、絵を描く担当の中で落ちている（GPU のドライバーや描画の仕組み＝Direct3D の版を疑う）。
import struct, sys
p=sys.argv[1]
b=open(p,'rb').read()
sig,ver,n,rva=struct.unpack_from('<4sIII',b,0)
streams={}
for i in range(n):
    t,size,r=struct.unpack_from('<III',b,rva+i*12)
    streams.setdefault(t,[]).append((size,r))
def ustr(r):
    l=struct.unpack_from('<I',b,r)[0]
    return b[r+4:r+4+l].decode('utf-16-le','replace')
exc_tid=None
if 6 in streams:
    size,r=streams[6][0]
    exc_tid=struct.unpack_from('<I',b,r)[0]
    code,flags,rec,addr=struct.unpack_from('<IIQQ',b,r+8)
    np_=struct.unpack_from('<I',b,r+8+24)[0]
    params=struct.unpack_from('<15Q',b,r+8+32)
    print('例外 スレッド',exc_tid,'コード',hex(code),'場所',hex(addr),'情報',[hex(x) for x in params[:np_]])
names={}
if 24 in streams:
    size,r=streams[24][0]
    cnt=struct.unpack_from('<I',b,r)[0]
    for i in range(cnt):
        tid,nr=struct.unpack_from('<IQ',b,r+4+i*12)
        names[tid]=ustr(nr)
print('スレッド名の数',len(names))
print('落ちたスレッドの名前:',names.get(exc_tid))
# modules
if 4 in streams:
    size,r=streams[4][0]
    cnt=struct.unpack_from('<I',b,r)[0]
    for i in range(cnt):
        base,sz=struct.unpack_from('<QI',b,r+4+i*108)
        nm=struct.unpack_from('<I',b,r+4+i*108+20)[0]
        name=ustr(nm)
        if 'UnityPlayer' in name or 'igd' in name.lower() or 'd3d12' in name.lower():
            print(hex(base),hex(sz),name)
