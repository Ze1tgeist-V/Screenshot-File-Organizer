"""Build the fixed-label Windows model from a verified, local Meta PE-Core Tiny checkpoint.
Python, torch and numpy are needed only to regenerate weights, not to use the executable.
"""
import hashlib, json, math, sys
from pathlib import Path
import numpy as np
import torch
from torch.nn import functional as F
home=Path(__file__).resolve().parent
sha="868f89f066b7c1ae51add02d2cb7b925fd051076282773f2ec3c71359fbdaf3b"
torch.set_num_threads(4)
torch.set_grad_enabled(False)
def load_weights(file):
    with open(file,"rb") as f:
        h=hashlib.sha256()
        for block in iter(lambda:f.read(1048576),b''): h.update(block)
        if h.hexdigest()!=sha: raise ValueError("The model does not match Meta's PE-Core-T16-384.pt.")
        f.seek(0)
        return torch.load(f,map_location="cpu",weights_only=True)

def labels(vocab):
    rows=[s.split('|') for s in (home/'prompts.txt').read_text(encoding="utf8").splitlines() if s.strip()]
    phrases=[template.format(p) for row in rows for p in row[1:] for template in ('{}','a screenshot of {}')]
    digest=hashlib.sha256(json.dumps(phrases).encode()).hexdigest()
    if vocab:
        from transformers import CLIPTokenizer
        tok=CLIPTokenizer(vocab_file=str(vocab/'vocab.json'),merges_file=str(vocab/'merges.txt'))
        ids=[tok.encode(p) for p in phrases]
        assert all(t[0]==49406 and t[-1]==49407 and len(t)<=32 for t in ids)
        (home/'tokens.json').write_text(json.dumps([digest,ids]))
    check,ids=json.loads((home/'tokens.json').read_text())
    if check!=digest: raise ValueError('Rebuild tokens with a local CLIP tokenizer directory.')
    return [r[0] for r in rows],torch.tensor([t+[0]*(32-len(t)) for t in ids])

def text_features(sd,ids):
    # Precompute the text tower once. Only the fixed class vectors ship.
    x=sd['token_embedding.weight'][ids]+sd['positional_embedding']
    def norm(x,k): return F.layer_norm(x,(512,),sd[k+'.weight'],sd[k+'.bias'])
    def linear(x,k): return F.linear(x,sd[k+'.weight'],sd[k+'.bias'])
    for i in range(12):
        key='transformer.resblocks.%d.'%i
        a=key+'attn.'
        qkv=F.linear(norm(x,key+'ln_1'),sd[a+'in_proj_weight'],sd[a+'in_proj_bias'])
        q,k,v=qkv.reshape(-1,32,3,8,64).permute(2,0,3,1,4)
        y=F.scaled_dot_product_attention(q,k,v,is_causal=True)
        x=x+linear(y.transpose(1,2).reshape(-1,32,512),a+'out_proj')
        x=x+linear(F.gelu(linear(norm(x,key+'ln_2'),key+'mlp.c_fc')),key+'mlp.c_proj')
    x=norm(x,'ln_final')[torch.arange(len(ids)),ids.argmax(dim=1)]@sd['text_projection']
    return F.normalize(F.normalize(x).reshape(-1,4,512).mean(1))

# A minimal protobuf writer for static, Windows ML compatible ONNX opset 11.
def varint(n):
    n=int(n)&((1<<64)-1)
    return bytes([n]) if n<128 else bytes([128|(n&127)])+varint(n>>7)
def field(num,v):
    if isinstance(v,str): v=v.encode()
    if isinstance(v,bytes):return varint(num*8+2)+varint(len(v))+v
    return varint(num*8)+varint(v)
def seq(num,values):return b''.join(field(num,v) for v in values)
def value(name,shape):
    dims=seq(1,[field(1,d) for d in shape])
    return field(1,name)+field(2,field(1,field(1,1)+field(2,dims)))
def attribute(k,v):
    if isinstance(v,list):return field(1,k)+seq(8,v)+field(20,7)
    return field(1,k)+field(3,v)+field(20,2)
class Graph:
    def __init__(self): self.nodes=[];self.params=[]
    def add(self,data):
        a=np.asarray(data)
        kind={'float32':1,'int64':7,'int8':3}[str(a.dtype)]
        name='p'+str(len(self.params))
        self.params.append(seq(1,a.shape)+field(2,kind)+field(8,name)+field(9,a.tobytes()))
        return name
    def op(self,op,*xs,count=1,**attrs):
        start='v'+str(len(self.nodes))
        ys=[start+'_'+str(i) for i in range(count)]
        self.nodes.append(seq(1,xs)+seq(2,ys)+field(3,start)+field(4,op)+seq(5,[attribute(k,v) for k,v in attrs.items()]))
        return ys[0] if count==1 else ys
    def save(self,out,n):
        graph=seq(1,self.nodes)+field(2,'PE-Core-T16-384')+seq(5,self.params)
        graph+=field(11,value('pixels',[1,3,384,384]))+field(12,value(out,[1,n]))
        (home/'pe.onnx').write_bytes(field(1,6)+field(2,'Convergence Development')+field(7,graph)+field(8,field(2,11)))
        return out

def vision(sd,emb):
    g=Graph()
    op,w=g.op,g.add
    def f(x):return w(np.float32(x))
    def shape(x,*dims):return op('Reshape',x,w(np.asarray(dims,dtype='int64')))
    def tr(x):return op('Transpose',x,perm=[0,2,1])
    def weight(m):
        # Int8 per output channel, expanded by constant folding once when the session loads.
        factor=m.abs().amax(0,keepdim=True).clamp(min=1e-10)/127
        quant=(m/factor).round().clamp(-127,127).to(torch.int8)
        return op('Mul',op('Cast',w(quant),to=1),w(factor))
    def linear(x,m,b):return op('Add',op('MatMul',x,weight(m.T)),w(b))
    def ln(x,key):
        diff=op('Sub',x,op('ReduceMean',x,axes=[1],keepdims=1))
        var=op('ReduceMean',op('Mul',diff,diff),axes=[1],keepdims=1)
        n=op('Div',diff,op('Sqrt',op('Add',var,f(1e-5))))
        return op('Add',op('Mul',n,w(sd[key+'.weight'])),w(sd[key+'.bias']))
    def fc(x,key):return linear(x,sd[key+'.weight'],sd[key+'.bias'])
    def mlp(x,key):
        h=fc(x,key+'.c_fc')
        erf=op('Erf',op('Mul',h,f(1/math.sqrt(2))))
        gelu=op('Mul',op('Mul',h,f(0.5)),op('Add',f(1),erf))
        return fc(gelu,key+'.c_proj')
    # Absolute and two-axis rotary positional embeddings. The class token has angle zero.
    freq=torch.arange(1,25)[:,None]/(10000**(torch.arange(16)/16))
    freq=freq.repeat_interleave(2,-1)
    angles=torch.cat([freq.repeat(24,1),freq.repeat_interleave(24,0)],dim=1)
    angles=F.pad(angles,(0,0,1,0))
    co=w(angles.cos());si=w(angles.sin()*torch.tensor([-1,1]*32))
    swap=w(torch.arange(64)^1)
    def rotate(x):
        return op('Add',op('Mul',x,co),op('Mul',op('Gather',x,swap,axis=2),si))
    def attn(x,base,pool=False):
        a=sd[base+'in_proj_weight']
        b=sd[base+'in_proj_bias']
        if pool:
            n,d=8,24
            q=w(F.linear(sd['attn_pool.probe'],a[:192],b[:192]).reshape(n,1,d))
            k,v=op('Split',linear(x,a[192:],b[192:]),count=2,axis=1,split=[192,192])
        else:
            n,d=3,64
            q,k,v=op('Split',linear(x,a,b),count=3,axis=1,split=[192]*3)
            q=rotate(op('Transpose',shape(q,577,n,d),perm=[1,0,2]))
        k,v=[op('Transpose',shape(t,577,n,d),perm=[1,0,2]) for t in (k,v)]
        if not pool:k=rotate(k)
        scores=op('MatMul',op('Mul',q,f(1/math.sqrt(d))),tr(k))
        z=op('MatMul',op('Softmax',scores,axis=2),v)
        z=shape(op('Transpose',z,perm=[1,0,2]),1 if pool else 577,192)
        return fc(z,base+'out_proj')
    z=op('Conv','pixels',w(sd['conv1.weight']),kernel_shape=[16,16],strides=[16,16])
    z=shape(tr(shape(z,1,192,576)),576,192)
    z=op('Concat',w(sd['class_embedding'].reshape(1,192)),z,axis=0)
    z=ln(op('Add',z,w(sd['positional_embedding'])),'ln_pre')
    for i in range(12):
        key='transformer.resblocks.%s.'%i
        z=op('Add',z,attn(ln(z,key+'ln_1'),key+'attn.'))
        z=op('Add',z,mlp(ln(z,key+'ln_2'),key+'mlp'))
    z=attn(ln(z,'ln_post'),'attn_pool.attn.',True)
    z=op('Add',z,mlp(ln(z,'attn_pool.layernorm'),'attn_pool.mlp'))
    z=op('MatMul',z,w(sd['proj']))
    z=op('Div',z,op('ReduceL2',z,axes=[1],keepdims=1))
    return g.save(op('MatMul',z,w(emb.T)),len(emb))

if __name__=='__main__':
    state=load_weights(sys.argv[1])
    names,tokens=labels(Path(sys.argv[2]) if len(sys.argv)>2 else None)
    emb=text_features(state,tokens)
    output=vision({key[7:]:v for key,v in state.items() if key.startswith('visual.')},emb)
    (home/'classes.txt').write_text('\n'.join([output]+names)+'\n',encoding='ascii')
    print(len(names),'classes. Model bytes:',(home/'pe.onnx').stat().st_size)
