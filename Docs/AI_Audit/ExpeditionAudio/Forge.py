import numpy as np, soundfile as sf, pathlib, json
from scipy.signal import butter,sosfilt
from scipy.ndimage import uniform_filter1d
dst=pathlib.Path(__file__).parent/'Clips'
dst.mkdir(exist_ok=True)
R=32000
pi=np.pi
rnd=np.random.default_rng(4382)
U=rnd.uniform
bank={}
def start(d):
 global t,T,N
 N=round(d*R);T=N/R;t=np.arange(N)/R
def wave(f,mod=0):return np.sin(2*pi*f*t+mod)
def noise(lo,hi):
 x=sosfilt(butter(3,[lo,hi],fs=R,btype="bandpass",output="sos"),rnd.normal(size=N))
 return x/(np.std(x)+1e-8)
def win(at,d):
 u=np.clip((t-at)/d,0,1)
 return np.sin(pi*u)**2
def env(at,d):return (t>=at)*np.exp(-np.maximum(t-at,0)/d)*np.minimum(np.maximum(t-at,0)*850,1)
def sweep(a,b):return wave(a,pi*(b-a)*t*t/T)
def rain(n,lo,hi,d=.028):
 x=np.zeros(N)
 for j in range(n):
  i=int(U(0,N));u=t[:min(N-i,int(6*d*R))]
  x[i:i+len(u)]+=U(.28,1)*np.sin(2*pi*U(lo,hi)*u)*np.exp(-u/d)*np.minimum(1000*u,1)
 return x
def grit(n):return rain(n,260,2000,.014)+.23*noise(1300,6800)
def hit(f,at=0,d=.17):
 return (wave(f,-3*np.exp(-np.maximum(0,t-at)*43))+.56*wave(f*1.49)+.7*noise(f,3*f))*env(at,d)+noise(800,4200)*env(at,.017)*.56
def ring(f,d=.28,at=0):
 return sum(wave(f*k)*v*env(at,d/k**.6) for k,v in [(1,1),(1.49,.54),(2.13,.49),(3.74,.34)])
def save(key,x,loop=False):
 x=x-np.mean(x)
 if loop:
  # Equal power overlap-add the pre-roll into the tail. The next sample
  # after the last tail sample is the first sample of the new loop.
  n=int(min(.32,T*.15)*R);u=np.linspace(0,pi/2,n)
  x[-n:]=x[-n:]*np.cos(u)+x[:n]*np.sin(u);x=x[n:]
 else:x*=np.clip(t/.004,0,1)*np.clip((T-t)/min(.08,T*.22),0,1)
 if loop:
  # Put the wrap at a quiet, shallow crossing before lossy encoding.
  k=np.argmin(np.abs(x)+np.abs(np.diff(x,prepend=x[0]))+uniform_filter1d(abs(x),32))
  x=np.roll(x,-k)
 x=np.tanh(x*.21/(np.std(x)+1e-8));x*=.61/np.max(abs(x))
 path=dst/(key+'.ogg');sf.write(path,x,R,format='OGG',subtype='VORBIS',compression_level=.72)
 y,r=sf.read(path);assert r==R and abs(y).max()<.83
 ratio=0
 if loop:
  ratio=abs(y[-1]-y[0])/(np.diff(y).std()+1e-7)
  assert ratio<4,(key,ratio)
 bank[key]=[round(len(y)/R,4),round(abs(y).max(),3),round(np.std(y),3),round(ratio,3)]
def loop(key,d,fn):start(d);save(key,fn(),True)
def ones(key,d,fn,n=1):
 for j in range(n):
  start(d);save(key+(str(j) if n>1 else ''),fn(U(.89,1.12)))
def air(lo=100):return noise(lo,lo*4)+.17*noise(950,3600)
def breath():return air(80)*(.22+.74*win(0,T*.5)+win(T*.52,T*.46))+.16*noise(65,84)
loop('Meadow',11,lambda:air(160)*(.54+.19*wave(.22))+.24*noise(1800,5300)*(.4+.32*wave(.67))+.23*wave(3730,2*wave(9))*win(2,2)*(.5+.45*wave(21))+.081*rain(70,2200,5000))
loop('Grid',11,lambda:.24*wave(82)+.33*wave(123,1.6*wave(.2))+noise(85,290)*(.2+win(2,5))+.22*sweep(361,98)*win(1,7)+.17*(ring(736,.17,6)+ring(982,.13,6.25)))
loop('Peaks',12,lambda:air(58)*(.56+.21*wave(.29))+.38*noise(420,490)*win(1,8)+.36*wave(64,4*wave(.3))*win(4,5)+.24*hit(82,7,1))
loop('Slabs',3.9,lambda:noise(58,154)+.53*grit(95)*(.28+.5*wave(.88))+.34*noise(270,296))
loop('Breath',4.5,breath)
loop('Pant',2.65,lambda:breath()+.45*noise(192,215)*win(.27,1.62)+.32*grit(38))
ones('Stride',1.13,lambda k:1.38*hit(62*k)+hit(117*k,.052)+.75*grit(54)*env(.08,.35),3)
ones('Inhale',.83,lambda k:(sweep(47,119)+noise(70,155)+.28*sweep(240,830)+.32*air(440))*(.05+(t/T)**1.6))
ones('Roar',1.67,lambda k:np.tanh(1.55*sum(sweep(f,f*.56) for f in [86,89,172,261,413])+.47*noise(90,600))*(1+.23*wave(26))*env(.01,.76)+.66*hit(65)+.23*air(210)*win(0,1.53))
loop('Pressure',1.68,lambda:air(90)+.49*noise(284,350)+.56*wave(113,2*wave(12)))
ones('Lift',1,lambda k:air(130)*win(0,.72)+.8*grit(36)*win(.15,.65)+1.5*air(250)*t**6)
ones('Stomp',1.38,lambda k:1.51*hit(55*k,0,.35)+hit(97*k,.067)+1.05*grit(84)*env(.04,.47)+.3*noise(60,99)*win(0,1.18),2)
ones('Draw',.94,lambda k:noise(76,203)*win(0,.9)+.44*grit(42)*win(.08,.65)+air(275)*(t/T)**5)
ones('Arc',.71,lambda k:(air(169)+.4*sweep(500,85))*env(0,.24)+.6*hit(93,.02))
ones('Palms',.94,lambda k:air(131)*(win(0,.61)+win(.22,.55))+.65*(sweep(79,218)+sweep(81,225))*t**2+air(460)*t**7)
ones('Clap',1.25,lambda k:1.8*noise(290,3600)*env(.006,.056)+hit(91)+hit(58,.054,.23)+grit(69)*env(.08,.41))
ones('Stone',.47,lambda k:hit(167*k,0,.068)+grit(19)*env(.018,.142),3)
ones('Fall',3.85,lambda k:grit(170)*win(0,2.25)+noise(61,152)*win(0,2.1)+sum(hit(f,a,.31) for a,f in [(.52,105),(.89,78),(1.38,55),(1.5,82),(1.86,106),(2.27,63)])*1.62+air(150)*env(1.39,.92)+grit(120)*env(1.41,.85))
for i,(key,period,f) in enumerate([('Roach',.74,134),('Wasp',.48,210),('Beetle',.96,92),('Ant',.24,620)]):
 if i==1:loop(key,2.32,lambda:sum(wave(f*h,h*(2*wave(4.16)+1.1*wave(17)))/h for h in range(1,6))*(.72+.22*wave(20))+.135*noise(160,960))
 else:
  start(period*4+.32)
  x=rain(230 if i==3 else 55,690,3900,.009)*.55
  for a in np.arange(0,T,period/2):
   x+=hit(f*U(.86,1.1),a,.064 if i==2 else .035)+noise(650,3300)*env(a+.04,.045)*.52
  if i==3:x+=noise(1800,2400)*win(.45,.31)*.53
  save(key,x,True)
 ones(key+'Warn',.75,lambda k:(sweep(f*1.48,2.73*f)+air(300+i*171)*.67+wave(f*2.4)*wave(29+i*8)*.53)*(.1+(t/T)**1.7) if i!=1 else (sweep(253,712)+.32*sweep(530,1450))*win(.01,.5)+(sweep(1640,190)+air(520))*win(.5,.25))
 ones(key+'Hit',.51,lambda k:hit(f*k)+grit(20)*env(.015,.12) if i!=1 else (noise(360,1360)+sweep(741,215))*env(0,.12),2)
 ones(key+'End',.54,lambda k:(grit(26)+.74*noise(f,4*f))*env(.01,.17)+hit(f*k,.021,.056) if i!=1 else (sweep(362*k,45)+.5*sweep(711*k,75))*(.7+.39*wave(31*k))*env(0,.29)+.3*grit(18)*env(.18,.17),3)
ones('Plate',.54,lambda k:ring(523*k,.13)+hit(206*k,0,.06),3)
ones('Break',.72,lambda k:grit(43)*env(0,.29)+hit(143*k)+ring(398*k,.14)*.61,2)
ones('Shell',.31,lambda k:hit(283*k,0,.037)+.6*grit(14)*env(.01,.08),3)
loop('Motor',2.4,lambda:wave(111,1.3*wave(4.1))+.57*wave(221)+.28*noise(90,344))
loop('Rotor',.32+63/(470/360*22),lambda:(noise(1100,4100)+wave(944,2*wave(13)))*(.58+.38*wave(470/360*22)))
ones('Spin',1.2,lambda k:(sweep(181,804)+.58*sweep(363,1612)+.47*noise(600,2100))*(t/T)**1.34)
loop('Girder',2.8,lambda:air(122)+.47*noise(356,397)+.33*wave(152,2*wave(3.6)))
ones('Drop',.5,lambda k:(air(155)+sweep(341,65))*(t/T))
ones('Metal',1.23,lambda k:hit(74*k)+ring(247*k,.37)*.7+ring(367*k,.46,.05)*.46+grit(46)*env(.06,.39),2)
ones('Charge',1.2,lambda k:(sweep(186,556)+.43*sweep(372,1112)+.42*rain(81,1700,4800,.008))*(t/T)**1.85+.19*wave(661,1.8*wave(9)))
ones('Beam',.68,lambda k:hit(110)+.43*sweep(1700,300)*env(.002,.17)+.38*(wave(282,2*wave(52))+noise(490,1400))*win(0,.64))
ones('Off',.42,lambda k:(sweep(537,93)+.54*air(450))*env(.01,.14))
for name,f in [('Marker',338),('Pulse',82),('Ion',551)]:
 loop(name,2.4,lambda:noise(f,f*1.48)+.47*wave(f*1.01,1.8*wave(2.34))+.16*air(420))
ones('Crystal',.8,lambda k:hit(148*k)+.83*ring(693*k,.24)+.41*ring(1450*k,.32,.05),3)
ones('Fracture',.6,lambda k:rain(49,830,3300)*env(0,.19)+hit(342*k,0,.03),3)
loop('Critical',1.79,lambda:rain(28,830,2600,.034)+.3*noise(250,780)+sum(ring(447,.07,tm) for tm in [.1,.34,.84,1.04,1.44]))
ones('Shatter',2,lambda k:hit(64,0,.34)+ring(560,.42)+rain(134,680,3100,.044)*env(.07,.75))
for nm,f in [('Grass',160),('Deck',248),('Rock',118)]:
 ones(nm,.43,lambda k:hit(f*k,0,.065)+(.75*noise(790,4700)*env(.03,.1) if nm=='Grass' else .53*ring(492*k,.109) if nm=='Deck' else .78*grit(14)*env(.026,.1)),3)
ones('Shot',.46,lambda k:hit(121*k,0,.085)+noise(400,4700)*env(.01,.051)+.39*ring(376*k,.132),3)
for name,notes,d in [('Click',[659,988],.14),('Confirm',[440,659,880],.4),('Entry',[330,494],.53),('Leave',[494,247],.49),('Round',[329,440,659],.72),('Start',[164,329,494,659],1.62),('Win',[164,247,329,415,494,659,988],3.6),('Retry',[330,247,164],1.5),('Notice',[587,440],.34)]:
 ones(name,d,lambda k:sum(ring(f,d*.18,j*d*.47/len(notes)) for j,f in enumerate(notes))+.15*air(320)*win(0,d))
(dst.parent/'levels.json').write_text(json.dumps(bank,indent=1))
print(len(bank),sum(v[0] for v in bank.values()),max(v[1] for v in bank.values()),max(v[3] for v in bank.values()))

