#!/usr/bin/env python3
"""Readable listing of a routine from its machine code: calls with their arguments, stores, tests (DQK, Pools, Death Knights).

    dqk_sym.py 5070D 52472:590          a routine of DQK.EXE by file offset (size from the decompiled text, or :N bytes)
    dqk_sym.py p:00bb:6874 k:0068:26f1  a routine of Pools / Death Knights by overlay unit and offset

The decompiled text loses the arguments of C calls and stops at calls it thinks never return; this does not. aN / vN are the
stack arguments / locals, (p)->N the field at N, b = byte, [XXXX] a DS cell, "nopop" = the argument list may run past its end.
A jump through a table prints nonsense behind it: list the cases by address. Needs capstone and ~/snap/ghidra/common.
"""
import sys,re,json,os
from capstone import Cs,CS_ARCH_X86,CS_MODE_16
from capstone.x86 import *
E=open(os.path.expanduser('~/snap/ghidra/common/dqk/DQK.EXE'),'rb').read()
OV=json.load(open(os.path.expanduser('~/snap/ghidra/common/dqk/dqkmap.json')))['overlays']
SZ={}
import glob
for f in glob.glob(os.path.expanduser('~/snap/ghidra/common/dqk/decomp/*.c')):
    for l in open(f,errors='replace'):
        m=re.match(r'//==== (\w+) lin \w+ size (\d+)',l)
        if m:SZ[int(m[1],16)]=int(m[2])
def res(seg,off):
    if PM:
        return seg*16+off
    if seg>=0x1F4E:
        me=[o for o in OV if o['file']<=CUR[0]]
        me=max(me,key=lambda o:o['file']) if me else OV[0]
        if seg>=me['link']:return me['file']+(seg-me['link'])*16+off
        lo=OV[3] if me['i'] in(4,5,6,7,8) else OV[0]
        return lo['file']+(seg-lo['link'])*16+off
    t=seg*16+off+0x2400
    b=E[t:t+10]
    if len(b)==10 and b[0] in(0x9a,0xe8):
        j=b.find(b'\xea',3,7)
        if j>0:
            o=int.from_bytes(b[j+1:j+3],'little');s=int.from_bytes(b[j+3:j+5],'little')
            i=int.from_bytes(b[8:10],'little')
            if i<12: return OV[i]['file']+((s-OV[i]['link'])*16+o)
            if s*16+o<0x32000:return s*16+o+0x2400
    return t
CUR=[0]
PM=None
DS=0x63A20
def st(o):
    b=E[DS+o:DS+o+90].split(b'\0')[0]
    return b.decode('latin1') if b and all(32<=c<127 for c in b) else None
NM={0x2AE39:'Y',0x2AE0A:'X',0x2AE69:'SIZE',0x30177:'NEARLIST',0x247E1:'ENDTURN',0x0B14E:'SAY',0x06DC4:'DOWN',0x06E6D:'REMOVE',0x086B2:'ADDEFF',0x08F04:'DAMAGE',0x08576:'SAVE',0x08658:'D',0x0868E:'Dg',0x0B314:'HAS',0x0921C:'GIVE',0x4E664:'WEAPON',0x4DF31:'STOPEFF',0x4DF4F:'READD',0x2AE99:'INDEX',0x244CD:'ENEMYSIDE',0x5BCDF:'CONE',0x2B9FD:'FACE',0x2ACCB:'DRAW',0x23CAF:'SHOT',0x23C23:'SOUND',0x246F6:'DIST',0x2A32A:'2A32A',0x30F35:'30F35'}
def h(n):return str(n) if -10<n<10 else hex(n) if n>=0 else '-'+hex(-n)
def tname(t):
    if not PM:return NM.get(t,'%05X'%t)
    n=PN(t);return PNM.get(n,n)
def PN(t):
    u=[x for x in PM if x['linear']<=t<x['linear']+x['size']]
    if not u:return 'x%05X'%t
    o=t-u[0]['linear']
    return '%s:%04x'%(u[0]['name'].replace('tpov_',''),o)
def popn(t):
    # pascal: find retf N
    for i in MD.disasm(E[t:t+6000],t):
        if i.mnemonic in('ret','retf'):
            return (i.operands[0].imm//2 if i.operands else 0)
    return 0
PNM={'0135:0ca2':'X','0135:0cca':'Y','0135:17f9':'2B9FD','0135:0baf':'2ACCB','00ec:1f07':'23CAF','00e2:13bf':'Dg','00e2:1374':'D','00e2:12c9':'SAVE','00e2:1d19':'DAMAGE','00ec:2cf6':'ENDTURN','00ec:1b08':'SAY','00ec:0c95':'0A43F','00ec:27c1':'HAS','00e2:0104':'REMOVE','00e2:0000':'DOWN','00e2:13e5':'ADDEFF','00e2:2039':'GIVE','00ec:29f3':'244CD','00e2:04dd':'07202'}
def run(a,n):
    CUR[0]=a
    I=list(MD.disasm(E[a:a+n],a));tg=set()
    for i in I:
        if i.mnemonic[0]=='j' or i.mnemonic=='loop':
            if i.operands and i.operands[0].type==X86_OP_IMM:tg.add(i.operands[0].imm&0xfffff)
    out=[];R={};stk=[];cmpv=[None];last=None
    def full(r):
        return {'al':'ax','bl':'bx','cl':'cx','dl':'dx'}.get(r,r)
    def rg(r):
        if r in('ah','bh','ch','dh'):return R.get(r,r)
        return R.get(full(r),r)
    def mem(i,o):
        m=o.mem;b=i.reg_name(m.base) if m.base else'';x=i.reg_name(m.index) if m.index else''
        seg=i.reg_name(m.segment) if m.segment else ''
        d=m.disp
        if d>32767:d-=65536
        s={1:'b',2:'',4:'d'}.get(o.size,'')
        if b=='bp' and not x:
            return ('a%X'%d if d>0 else 'v%X'%-d)+('.b' if o.size==1 else '')
        if not b and not x:return s+'[%04X]'%(d&0xffff)
        p=rg(b) if b!='bp' else 'bp'
        if x:p+='+'+rg(x)
        if seg=='es':return '(%s)->%s%s'%(p,s,'%X'%d if d>=0 else '-%X'%-d)
        return s+'%s[%s+%X]'%(seg+':' if seg else '',p,d&0xffff)
    def val(i,o):
        if o.type==X86_OP_IMM:return h(o.imm)
        if o.type==X86_OP_REG:return rg(i.reg_name(o.reg))
        return mem(i,o)
    def emit(s):out.append('  '+s)
    k=0
    for i in I:
        if i.address in tg:
            out.append('%05X:'%i.address);R={}
        m=i.mnemonic;o=i.operands
        if m in('push',):
            v=val(i,o[0])
            stk.append(v)
        elif m=='pop':
            if stk and i.reg_name(o[0].reg)!='bp':stk.pop()
            if i.reg_name(o[0].reg) not in('cx','bp','ds','si','di'):R[i.reg_name(o[0].reg)]='pop'
        elif m in('lcall','call'):
            if m=='lcall' and len(o)==2:t=res(o[0].imm,o[1].imm)
            elif o[0].type==X86_OP_IMM:t=o[0].imm&0xfffff
            else:t=None
            j=I.index(i)+1;c=0
            while j<len(I) and I[j].mnemonic=='pop' and I[j].op_str=='cx':c+=1;j+=1
            if not c and j<len(I) and I[j].mnemonic=='add' and I[j].op_str.startswith('sp'):c=I[j].operands[1].imm//2
            if PM and t is not None and not c:
                cc=popn(t);ar0=stk[-1-cc:-1] if (stk and stk[-1]=='cs') else stk[-cc:]
                if stk and stk[-1]=='cs':stk.pop()
                if cc:del stk[-cc:]
                k+=1;emit('r%d=%s(%s)'%(k,tname(t),', '.join(z for z in ar0 if z not in('ss','ds') )));R={'ax':'r%d'%k};continue
            cs=1 if stk and stk[-1]=='cs' else 0
            if cs:stk.pop()
            ar=stk[-c:][::-1] if c else []
            A=[];q=0
            while q<len(ar):
                if q+1<len(ar) and ar[q+1]=='ds':
                    try:s=st(int(ar[q],16))
                    except:s=None
                    A.append('%s"%s"'%(ar[q][2:],s) if s is not None else 'ds:'+ar[q]);q+=2
                elif q+1<len(ar) and ar[q+1]=='ss':A.append(ar[q]);q+=2
                else:A.append(ar[q]);q+=1
            if not c and stk:A=['nopop']+[z for z in stk[-10:][::-1] if z not in('ss','ds')]
            k+=1
            emit('r%d=%s(%s)'%(k,tname(t) if t is not None else 'ind '+i.op_str,', '.join(A)));R={'ax':'r%d'%k}
        elif m in('add','sub') and o[0].type==X86_OP_REG and i.reg_name(o[0].reg)=='sp':
            if m=='add':
                c=o[1].imm//2
                if c:del stk[-c:]
        elif m in('les','lds'):
            R[i.reg_name(o[0].reg)]=mem(i,o[1])
        elif m=='lea':
            R[i.reg_name(o[0].reg)]='&'+mem(i,o[1])
        elif m in('mov','movzx','movsx'):
            if o[0].type==X86_OP_REG:
                r=i.reg_name(o[0].reg)
                if r in('ah','dh','bh','ch'):
                    if o[1].type==X86_OP_IMM and o[1].imm==0:continue
                    R[r]=val(i,o[1]);continue
                if r in('ds','es','bp','sp','ss'):R[r]=val(i,o[1]);continue
                R[full(r)]=val(i,o[1])
            else:emit('%s = %s'%(mem(i,o[0]),val(i,o[1])))
        elif m in('cbw','cdq','cwd','cwde','nop','push bp','cld'):pass
        elif m in('xor','sub') and o[0].type==X86_OP_REG and o[1].type==X86_OP_REG and o[0].reg==o[1].reg:
            R[full(i.reg_name(o[0].reg))]='0'
        elif m in('cmp',):cmpv[0]=(val(i,o[0]),val(i,o[1]))
        elif m=='test':cmpv[0]=('%s & %s'%(val(i,o[0]),val(i,o[1])),'0')
        elif m=='or' and o[0].type==X86_OP_REG and o[1].type==X86_OP_REG and o[0].reg==o[1].reg:cmpv[0]=(val(i,o[0]),'0')
        elif m in('add','sub','and','or','xor','shl','shr','sar','sal','adc','sbb','imul') and len(o)>=2:
            op={'add':'+','sub':'-','and':'&','or':'|','xor':'^','shl':'<<','sal':'<<','shr':'>>','sar':'>>s','adc':'+c','sbb':'-c','imul':'*'}[m]
            if len(o)==3:v='(%s%s%s)'%(val(i,o[1]),op,val(i,o[2]))
            else:v='(%s%s%s)'%(val(i,o[0]),op,val(i,o[1]))
            if o[0].type==X86_OP_REG:R[full(i.reg_name(o[0].reg))]=v
            else:emit('%s %s= %s'%(mem(i,o[0]),op,val(i,o[1])))
            cmpv[0]=(v,'0')
        elif m in('inc','dec','neg','not'):
            op={'inc':'+1','dec':'-1','neg':'*-1','not':'~'}[m]
            if o[0].type==X86_OP_REG:R[full(i.reg_name(o[0].reg))]='(%s%s)'%(val(i,o[0]),op)
            else:emit('%s %s'%(mem(i,o[0]),{'inc':'++','dec':'--'}.get(m,op)))
            cmpv[0]=(val(i,o[0]),'0')
        elif m in('mul','imul'):
            R['ax']='(%s*%s)'%(R.get('ax','ax'),val(i,o[0]))
        elif m in('div','idiv'):
            q=R.get('ax','ax');v=val(i,o[0]);R['ax']='(%s/%s)'%(q,v);R['dx']='(%s%%%s)'%(q,v);R['ah']='(%s%%%s)'%(q,v)
        elif m[0]=='j':
            if o[0].type==X86_OP_IMM:
                t='%05X'%(o[0].imm&0xfffff)
                if m=='jmp':
                    if (o[0].imm&0xfffff)!=i.address+i.size:emit('goto '+t);R={}
                else:
                    c={'je':'==','jne':'!=','jb':'<u','jae':'>=u','ja':'>u','jbe':'<=u','jl':'<','jge':'>=','jg':'>','jle':'<=','js':'<0','jns':'>=0'}.get(m,m)
                    emit('if %s %s %s -> %s'%((cmpv[0] or('?','?'))[0],c,(cmpv[0] or('?','?'))[1],t))
            else:emit(m+' '+i.op_str)
        elif m in('ret','retf','leave'):
            if m!='leave':emit('ret %s'%R.get('ax',''))
        else:emit('%s %s'%(m,i.op_str))
    out=[re.sub(r'(\w+)<<1\)<<1\)',r'\1*4)',l) for l in out]
    print('==== %05X size %d'%(a,n));print('\n'.join(l for l in out if l.strip()not in('sp = bp','push bp')))
MD=Cs(CS_ARCH_X86,CS_MODE_16);MD.detail=True
def go(argv):
    global E,PM,DS
    for x in argv:
        if x[1]==':':
            nm={'p':'pod110','k':'dkok110'}[x[0]];B=os.path.expanduser('~/snap/ghidra/common/%s/%s.export/'%(nm,nm))
            E=open(B+'image.bin','rb').read();PM=json.load(open(B+'map.json'))['units']
            _,sg,of,*n=x.split(':')
            u=[z for z in PM if z['name'].replace('tpov_','')==sg][0]
            fs=sorted(int(m[1],16) for m in re.finditer(r'(?m)^//==== \w+:(\w+)',open(os.path.expanduser('~/snap/ghidra/common/%s/decomp/%s.c'%(nm,u['name'])),errors='replace').read()))
            o=int(of,16);nx=[f for f in fs if f>o]
            nn=int(n[0]) if n else ((nx[0] if nx else u['size'])-o)
            run(u['linear']+o,nn);E=open(os.path.expanduser('~/snap/ghidra/common/dqk/DQK.EXE'),'rb').read();PM=None;continue
        a,*n=x.split(':');a=int(a,16)
        run(a,int(n[0]) if n else SZ.get(a,200))
if __name__=='__main__':go(sys.argv[1:])
