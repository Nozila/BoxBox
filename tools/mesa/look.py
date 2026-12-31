# python look.py <thing> <file.png> [r,g,b]: how one picture looks over the page, with its light in a colour.
import sys
from trace import *
q=np.load('out/%s-%s.npz'%(sys.argv[1],sys.argv[4] if len(sys.argv)>4 else 'up')); a,g,s=q['a'],q['g'],q['s']; c=np.array([float(v) for v in (sys.argv[3] if len(sys.argv)>3 else '.16,.86,.98').split(',')],F); bg=np.full(a.shape[:2]+(3,),.115,F)
bg=bg*(1-a[...,3:])+a[...,:3]*a[...,3:]; g=(g*.92)[...,None]; bg=bg*(1-g)+c*g
for i in range(min(3,s.shape[-1]) if sys.argv[1]=='mouse' else min(6,s.shape[-1])): bg=bg*(1-s[...,i:i+1])+(c if sys.argv[1]=='mouse' else np.array([1,.84,.1],F))*s[...,i:i+1]
png(sys.argv[2],bg)
