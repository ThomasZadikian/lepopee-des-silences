#!/usr/bin/env python3
"""Original procedural Foley. No samples, music, or external audio sources.
Requires numpy and scipy; deterministic seed for reproducibility.
"""
from argparse import ArgumentParser
from pathlib import Path
import numpy as np
from scipy import signal
from scipy.io import wavfile

parser = ArgumentParser(description=__doc__)
parser.add_argument("--output-dir", type=Path, default=Path(__file__).resolve().parents[1]/"assets/audio",
                    help="Write the generated WAV files here instead of changing game assets.")
ROOT = parser.parse_args().output_dir.resolve()
SR=32000
rng=np.random.default_rng(20261225)
def tt(s): return np.arange(round(SR*s))/SR
def band(t, lo, hi):
    return signal.sosfilt(signal.butter(2,[lo,hi],fs=SR,btype="bandpass",output="sos"),rng.normal(size=len(t)))
def env(t,atk,dec): return (1-np.exp(-t/atk))*np.exp(-t/dec)
def thud(t,f,dec=.055): return np.sin(2*np.pi*(f*t+28*(1-np.exp(-24*t))/24))*env(t,.002,dec)
def at(buf,src,start,weight=1):
    i=round(start*SR); n=min(len(src),len(buf)-i)
    if n>0: buf[i:i+n]+=weight*src[:n]
def edge(y,seconds=.018):
    n=min(round(seconds*SR),len(y)//2); ramp=np.sin(np.linspace(0,np.pi/2,n))**2
    y[:n]*=ramp; y[-n:]*=ramp[::-1]; return y
def scaled(y,peak):
    y=y-np.mean(y); return y*(peak/max(.00001,np.max(np.abs(y))))
def save(path,y,loop=False):
    path=ROOT/path;path.parent.mkdir(parents=True,exist_ok=True)
    y=np.clip(y,-.96,.96)
    if loop:
        # Ambient bands lie below 8 kHz. Resample to 16 kHz, keeping
        # whole periods for seamless WAV loops (Godot imports QOA).
        y=signal.resample_poly(y,1,2,axis=0,padtype="wrap")
        wavfile.write(path,SR//2,(np.clip(y,-.96,.96)*32767).astype(np.int16))
    else:wavfile.write(path,SR,(y*32767).astype(np.int16))
def foot(kind,i):
    t=tt(.31+rng.uniform(0,.05)); a=thud(t,rng.uniform(64,99))
    if kind=="earth":
        y=.40*a+.6*band(t,160,1900)*env(t,.002,.055)
        y+=.35*band(t,600,4900)*env(t,.02,.08)
    elif kind=="grass":
        y=.22*a+1.3*band(t,450,7000)*env(t,.009,.08)+.25*band(t,180,850)*env(t,.004,.08)
        for start in rng.uniform(.018,.19,8):
            u=tt(.075);at(y,band(u,1500,7900)*env(u,.002,.016),start,rng.uniform(.09,.30))
    elif kind=="gravel":
        y=.35*a+.5*band(t,250,3100)*env(t,.003,.065)
        for start in rng.uniform(0,.16,11):
            u=tt(.06);at(y,band(u,1100,9000)*env(u,.001,.012),start,rng.uniform(.14,.43))
    elif kind=="stone":
        y=.55*a+.65*band(t,450,3900)*env(t,.0009,.03)+.15*band(t,2500,10000)*env(t,.001,.018)
        y+=.06*np.sin(2*np.pi*rng.uniform(275,370)*t)*env(t,.003,.075)
    elif kind=="wet-stone":
        y=.4*a+.34*band(t,350,3300)*env(t,.001,.035)+.7*band(t,900,7400)*env(t,.007,.063)
        for start in rng.uniform(.025,.11,4):
            u=tt(.085);f=rng.uniform(280,800);at(y,np.sin(2*np.pi*(f*u+170*u*u))*env(u,.001,.027),start,.11)
    elif kind=="wood":
        y=.50*a+.24*band(t,280,2800)*env(t,.001,.045)
        for f in [rng.uniform(135,180),rng.uniform(260,340),rng.uniform(550,660)]:
            y+=.08*np.sin(2*np.pi*f*t)*env(t,.001,.065)
    # A lighter toe contact instead of an identical echo.
    u=tt(.16);at(y,band(u,320,3500)*env(u,.001,.037)+.15*thud(u,103),.095+rng.uniform(-.015,.02),.25)
    return scaled(edge(y,.005),.44)
for kind in ("earth","grass","gravel","stone","wet-stone","wood"):
    for n in range(1,5):save(f"steps/{kind}-{n}.wav",foot(kind,n))
# Stationary periodic beds + randomly spaced details. FFT bands wrap exactly.
def periodic(d,lo,hi):
    n=round(d*SR); f=np.fft.rfftfreq(n,1/SR); z=np.fft.rfft(rng.normal(size=n))
    shape=(1-np.exp(-(f/max(lo,1))**4))*np.exp(-(f/hi)**5)
    x=np.fft.irfft(z*shape,n);return x/(np.std(x)+1e-8)
def ringing_event(y,u,start):
    i=int(start*SR)%len(y); j=min(len(u),len(y)-i);y[i:i+j]+=u[:j]
    if j<len(u):y[:len(u)-j]+=u[j:]
D=24
t=tt(D)
def bed(kind):
    if kind=="forest":
        y=.27*periodic(D,45,280)*(.65+.25*np.sin(2*np.pi*t/8))+.24*periodic(D,600,3500)*(.8+.15*np.sin(2*np.pi*t/6))
        for st in [2.4,8.9,17.1,21.7]:
            u=tt(.6);phase=2*np.pi*(1900*u+140*np.sin(2*np.pi*u*2.7)/(2*np.pi*2.7))
            call=np.sin(phase+np.sin(2*np.pi*21*u))*(np.sin(np.pi*u/.6)**2)
            ringing_event(y,.037*call,st)
    elif kind=="cave":
        y=.22*periodic(D,24,155)+.16*periodic(D,180,850)
        for st in [1.1,5.4,12.0,18.3,22.2]:
            u=tt(.8);f=rng.uniform(360,650)
            knock=(np.sin(2*np.pi*(f*u+450*u*u))+0.24*np.sin(2*np.pi*2.3*f*u))*env(u,.003,.12)
            ringing_event(y,.22*knock,st);ringing_event(y,.065*knock,st+.16)
    elif kind=="water":
        y=.24*periodic(D,170,1150)+.16*periodic(D,1100,4200)
        for st in rng.uniform(0,D,80):
            u=tt(.12);f=rng.uniform(360,1300);g=np.sin(2*np.pi*(f*u-1100*u*u))*env(u,.004,.045)
            ringing_event(y,.085*g,st)
    elif kind=="fire":
        y=.18*periodic(D,85,510)+.11*periodic(D,1200,6500)
        for st in rng.uniform(0,D,110):
            u=tt(.10);g=band(u,800,11000)*env(u,.0005,.016)
            ringing_event(y,rng.uniform(.10,.33)*g,st)
    elif kind=="magic":
        y=.06*periodic(D,38,190)+.15*periodic(D,900,3800)*(.72+.21*np.sin(2*np.pi*t/4))+.09*periodic(D,150,480)
    elif kind=="wind":
        y=(.30*periodic(D,30,300)+.13*periodic(D,430,2100))*(.6+.3*np.sin(2*np.pi*t/8)+.09*np.cos(2*np.pi*t/3))
    return y
# Stereo for the world beds, mono for actual localized sources.
for k in ["forest","cave","wind"]:
    mid=bed(k);side=periodic(D,100,3200)*.05
    y=np.stack([mid+side,mid-side],axis=1)
    save(f"ambience/{k}.wav",scaled(y,.45),True)
for k in ["water","fire","magic"]:
    save(f"ambience/{k}.wav",scaled(bed(k),.5),True)
def cue(kind):
    dur={"pickup":.50,"rune":1.10,"veil":.95,"lantern":.26,"foliage":.65,"rock":1.40,"rumble":2.4,"splash":.72,"door":1.3,"growl":1.25,"impact":.36,"flame":1.0}[kind]
    t=tt(dur)
    if kind=="pickup":
        y=.5*band(t,1000,7000)*env(t,.006,.047)+.25*np.sin(2*np.pi*890*t)*env(t,.003,.11)+.16*np.sin(2*np.pi*1423*t)*env(t,.007,.065)
    elif kind in ("rune","veil"):
        e=np.sin(np.pi*np.clip(t/dur,0,1))**1.4
        y=.6*band(t,320,3300)*e+.08*np.sin(2*np.pi*(210*t+140*t*t))*e+.025*np.sin(2*np.pi*(981*t+412*t*t))*e
        y+=.18*band(t,1400,8500)*env(t,.07,.35)
    elif kind=="lantern":
        y=.26*band(t,500,6300)*env(t,.001,.04)+.18*np.sin(2*np.pi*1158*t)*env(t,.002,.055)+.09*np.sin(2*np.pi*2387*t)*env(t,.003,.034)
    elif kind=="foliage":
        y=band(t,750,8500)*env(t,.035,.16)+.28*band(t,170,870)*env(t,.015,.11)
        for st in [.05,.11,.21,.33]:
            u=tt(.16);at(y,band(u,1000,7000)*env(u,.003,.037),st,.35)
    elif kind in ("rock","door","rumble"):
        y=band(t,42,270)*env(t,.04,.65)+.65*band(t,210,2100)*env(t,.09,.43)
        for st in np.linspace(.08,dur*.60,7):
            u=tt(.30);at(y,thud(u,rng.uniform(48,110))+.3*band(u,300,4600)*env(u,.001,.075),st,rng.uniform(.22,.55))
        if kind=="door":y+=.4*band(t,130,570)*env(t,.008,.28)
    elif kind=="splash":
        y=.35*band(t,130,1800)*env(t,.001,.21)+.52*band(t,1000,8200)*env(t,.01,.16)
        for st in rng.uniform(.05,.4,9):
            u=tt(.12);f=rng.uniform(260,930);at(y,np.sin(2*np.pi*(f*u+360*u*u))*env(u,.003,.029),st,.16)
    elif kind=="growl":
        # Stylized creature growl, not sampled animal audio.
        f=72+9*np.sin(2*np.pi*3.4*t)+11*np.exp(-3*t);phase=2*np.pi*np.cumsum(f)/SR
        voiced=sum(np.sin(h*phase+np.sin(2*np.pi*t*5+h))/(h**.81) for h in range(1,8))
        y=(.33*voiced+.68*band(t,85,900)+.15*band(t,950,4200))*np.sin(np.pi*t/dur)**1.5*(.74+.26*np.sin(2*np.pi*17*t)**2)
    elif kind=="impact":
        y=.6*thud(t,92)+.48*band(t,300,4800)*env(t,.001,.035)
    elif kind=="flame":
        y=(.55*band(t,70,600)+.64*band(t,450,5000))*(1-np.exp(-45*t))*np.exp(-4.3*t)
    return scaled(edge(y,.011),.57)
for k in ["pickup","rune","veil","lantern","foliage","rock","rumble","splash","door","growl","impact","flame"]:
    save(f"cues/{k}.wav",cue(k))
print("42 original files in",ROOT)
