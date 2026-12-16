"""Optional offline training. The app only needs the compact forest in labels.bin."""
from pathlib import Path
import struct
import random as rnd
import cv2
import numpy as np
from sklearn.ensemble import RandomForestClassifier
from sklearn.metrics import confusion_matrix

rnd.seed(4123)
np.random.seed(4123)
ri, pick = rnd.randint, rnd.choice
W,H=128,96
labels=["Screenshot","Spreadsheet","Chat","Code","Document","Gallery","Chart","Dialog","Landscape"]
def sample(kind):
    # Procedural thumbnails. No personal photos or screenshots are training inputs.
    bg=ri(15,65) if ri(0,1) else ri(217,255)
    fg=ri(165,255) if bg<100 else ri(5,85)
    panel=bg+ri(6,40)*(1 if bg<100 else -1)
    a=np.full((H,W,3),bg,dtype=np.uint8)
    def box(x,y,w,h,c):
        a[max(0,y):y+h,max(0,x):x+w]=c
    def color():
        return [ri(20,240) for _ in range(3)]
    def line(x,y,w,c,step=1):
        while w>1:
            l=min(ri(2,8),w)
            box(x,y,l,step,c if c is not None else color())
            w-=l+1
            x+=l+1
    t=ri(0,14)
    left=pick([0,0,ri(13,31)])
    box(0,0,W,t,panel)
    if t>3: line(3,t//2,ri(16,100),fg)
    if left:
        box(0,t,left,H,panel)
        for y in range(t+3,H,ri(3,7)): line(2,y,ri(5,left-2),fg)
    if kind==1:
        rh,rw=ri(3,10),ri(8,25)
        for y in range(t,H,rh):
            box(left,y,W,1,panel)
            for x in range(left,W,rw):
                if ri(0,4): line(x+1,y+rh//2,ri(2,rw-1),fg)
        for x in range(left,W,rw): box(x,t,1,H,panel)
        if ri(0,1): box(left,t,W,rh,color())
    elif kind==2:
        right=ri(0,19)
        box(W-right,t,right,H,panel)
        y=t+ri(1,6)
        messages=ri(0,1)
        while y<88:
            l=ri(21,65)
            x=left+ri(1,5) if not messages or ri(0,1) else W-right-l-4
            n=ri(1,3)
            box(x,y,ri(3,6),5,color())
            if messages: box(x+7,y-1,l,n*3+3,panel)
            line(x+7,y,ri(10,22),color())
            for i in range(n): line(x+7,y+(i+1)*3,ri(8,l),fg)
            y+=3*n+ri(5,10)
        box(left+3,89,W-left-right-6,6,panel)
    elif kind==3:
        x=left+ri(0,6)
        for y in range(t+2,H,ri(2,4)):
            if ri(0,5): line(x+4+4*ri(0,5),y,ri(7,78),None)
            box(x,y,2,1,fg)
    elif kind==4:
        w=ri(44,min(103,W-left-4))
        x=(W+left-w)//2
        if ri(0,1):
            box(left,t,W,H,panel)
            box(x-3,t+1,w+6,H,bg)
        line(x,t+4,w*2//3,fg,3)
        for y in range(t+11,H,ri(2,4)):
            if ri(0,6): line(x,y,w-ri(0,5) if ri(0,5) else w//2,fg)
    elif kind==5:
        cols=ri(2,7)
        cw=(W-left)//cols
        h=ri(12,42)
        for y in range(t+1,H,h):
            for x in range(left,W-4,cw):
                box(x+1,y,cw-2,h-3,color())
                box(x+2,y+ri(1,h//3),cw-4,h//2,color())
                line(x+1,y+h-2,cw-2,fg)
    elif kind==6:
        x,y=left+8,ri(69,89)
        box(x,t+5,1,y-t-5,fg)
        box(x,y,W-x-6,1,fg)
        c=color()
        if ri(0,1):
            for k in range(x+2,W-8,ri(5,13)):
                height=ri(4,y-t-9)
                box(k,y-height,ri(3,7),height,c)
        else:
            for j in range(ri(1,3)):
                pts=np.array([(k,ri(t+8,y-1)) for k in range(x+2,W-5,ri(3,9))],np.int32)
                cv2.polylines(a,[pts],False,color(),1)
        for u in range(x+3,W,12): line(u,y+3,8,fg)
    elif kind==7:
        if ri(0,1): a[:]=cv2.GaussianBlur(sample(ri(1,6)),(5,5),2)//2
        else: a[:]=ri(15,125)
        w,h=ri(32,85),ri(15,55)
        x,y=(W-w)//2+ri(-6,6),(H-h)//2+ri(-8,8)
        box(x-1,y-1,w+2,h+2,panel)
        box(x,y,w,h,bg)
        line(x+3,y+3,w//2,fg,2)
        for k in range(y+8,y+h-6,4): line(x+3,k,ri(15,w-6),fg)
        box(x+w-17,y+h-6,14,4,color())
    elif kind==8:
        sky=pick([[80,156,225],[160,187,214],[245,147,79],[121,182,229],[187,201,210]])
        start=ri(24,66)
        a[:]=np.clip(np.array(sky)+np.linspace(-40,82,H)[:,None,None],0,255)
        for k in range(3):
            y=min(H-3,start+k*ri(10,20))
            pts=np.array([(0,H)]+[(i,ri(y-13,y+7)) for i in range(0,W+15,8)]+[(W,H)],np.int32)
            cv2.fillPoly(a,[pts],pick([[24,63,50],[80,109,70],[62,91,120],[136,112,84],[30,46,78],[119,130,146]]))
        a=np.clip(a.astype(float)+np.random.randn(H,W,1)*ri(2,19),0,255).astype(np.uint8)
    else:
        if ri(0,1):
            u=ri(2,66)
            a=cv2.resize(np.random.randint(0,256,(u,u,3),np.uint8),(W,H))
        for j in range(ri(0,35)):
            x,y=ri(0,123),ri(0,94)
            if ri(0,1): box(x,y,ri(3,63),ri(1,30),color())
            else: line(x,y,ri(4,105),fg)
    if ri(0,4): a=cv2.GaussianBlur(a,(3,3),rnd.uniform(.35,.92))
    return a

def features(rgb):
    a=rgb.astype(np.float32)
    g=a.mean(axis=2)
    s=a.max(axis=2)-a.min(axis=2)
    dx=np.abs(np.diff(g,axis=1,prepend=g[:,:1]))
    dy=np.abs(np.diff(g,axis=0,prepend=g[:1]))
    planes=np.stack([g,s,dx,dy,a[:,:,2]-a[:,:,0],(dx>24)*100.,(dy>24)*100.])
    values=[]
    for ny,nx in [(1,1),(3,4)]:
        values.extend(planes.reshape(7,ny,H//ny,nx,W//nx).mean(axis=(2,4)).ravel())
    for edges,axis in [(dx,0),(dy,1)]:
        p=edges.mean(axis=axis)
        values.extend([np.std(p),p.max(),np.mean(p<1.5)])
    values.extend([g.std(),s.std()])
    return values

def dataset(n):
    classes=np.repeat(np.arange(len(labels)),n)
    return np.array([features(sample(k)) for k in classes]),classes

data,classes=dataset(660)
model=RandomForestClassifier(n_estimators=40,max_depth=11,min_samples_leaf=3,random_state=173,n_jobs=3)
model.fit(data,classes)
test,truth=dataset(80)
print("Synthetic holdout only, rows are true classes")
print(confusion_matrix(truth,model.predict(test)))
with (Path(__file__).parent.parent/'labels.bin').open('wb') as f:
    f.write(struct.pack('<ii',len(labels),len(model.estimators_)))
    for label in labels:
        f.write(bytes([len(label)])+label.encode('ascii'))
    for tree in model.estimators_:
        tr=tree.tree_
        f.write(struct.pack('<i',tr.node_count))
        for i in range(tr.node_count):
            feature=tr.feature[i]
            if feature<0: feature=-1-int(np.argmax(tr.value[i][0]))
            f.write(struct.pack('<hfhh',feature,tr.threshold[i],tr.children_left[i],tr.children_right[i]))
