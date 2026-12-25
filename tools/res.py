import struct,sys
def entry(t,n,d,lang=0):
 h=struct.pack('<HHHH',0xffff,t,0xffff,n)+struct.pack('<IHHII',0,0x1030,lang,0,0)
 b=struct.pack('<II',len(d),8+len(h))+h+d
 return b+b'\0'*(-len(b)%4)
ico=open(sys.argv[1],'rb').read();n=struct.unpack('<H',ico[4:6])[0]
out=struct.pack('<II',0,32)+struct.pack('<HHHH',0xffff,0,0xffff,0)+b'\0'*16;grp=struct.pack('<HHH',0,1,n)
for i in range(n):
 w=ico[6+16*i:22+16*i];size,off=struct.unpack('<II',w[8:]);out+=entry(3,i+1,ico[off:off+size]);grp+=w[:12]+struct.pack('<H',i+1)
out+=entry(14,1,grp)
man=open(sys.argv[3],'rb').read()
def align(b):return b+b'\0'*(-len(b)%4)
def node(key,value=b'',kids=b'',text=False):
 body=align(b'\0'*6+(key+'\0').encode('utf-16le'))+value
 if kids:body=align(body)+kids
 return struct.pack('<HHH',len(body),len(value)//2 if text else len(value),1 if text else 0)+body[6:]
v=[int(x) for x in (sys.argv[4]+'.0.0.0').split('.')[:4]];num=struct.pack('<II',v[0]<<16|v[1],v[2]<<16|v[3])
names=[('CompanyName','rdramos1'),('FileDescription','Instalador da Astéria'),('FileVersion','.'.join(map(str,v))),('InternalName','Instalar-Asteria.exe'),('LegalCopyright','github.com/rdramos1/AsteriaEngine'),('OriginalFilename','Instalar-Asteria.exe'),('ProductName','Astéria Engine'),('ProductVersion',sys.argv[4])]
strings=b''.join(align(node(k,(t+'\0').encode('utf-16le'),text=True)) for k,t in names)
ver=node('VS_VERSION_INFO',struct.pack('<II',0xFEEF04BD,0x10000)+num+num+struct.pack('<IIIIIII',0x3f,0,4,1,0,0,0),align(node('StringFileInfo',kids=node('040904b0',kids=strings)))+node('VarFileInfo',kids=node('Translation',struct.pack('<HH',0x409,1200))))
out+=entry(16,1,ver)
out+=entry(24,1,man);open(sys.argv[2],'wb').write(out)
