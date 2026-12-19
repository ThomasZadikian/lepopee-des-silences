// Notes in semitones above A3. Each phrase leaves space for dialogue.
const motifs: Record<string,number[]> = {
  ordinaire:[0,7,12], deuil:[3,0,-5,-9], fete:[0,4,7,12,11,7],
  melancolique:[7,3,2], hostile:[-12,-11,-5,-12], assoupi:[-5,0,7,0],
  curieux:[7,14,9,16], bienveillant:[0,4,7,9,12], oublie:[-7,0,1,-7],
}

export function palaceSound() {
  let audio:AudioContext|undefined
  let master:GainNode|undefined
  let timer:number|undefined
  let key = ''
  function stop() {
    window.clearTimeout(timer)
    if (master && audio) master.gain.setTargetAtTime(0,audio.currentTime,.04)
    key = ''
  }
  function play(theme:string, volume:number) {
    if (volume<=0) { stop(); return }
    if (!window.AudioContext || !Object.hasOwn(motifs,theme)) return
    audio ??= new AudioContext()
    const ctx = audio
    if (ctx.state === 'suspended') void ctx.resume().catch(()=>{})
    if (key===theme && master) { master.gain.setTargetAtTime(volume*.14,ctx.currentTime,.06); return }
    stop()
    key = theme
    const bus = master = ctx.createGain()
    bus.connect(ctx.destination)
    bus.gain.value = volume*.14
    function phrase() {
      if (key!==theme || ctx.state==='closed') return
      const tempo = theme==='fete' ? .43 : theme==='assoupi' ? 1.65 : 1.05
      if (ctx.state==='running') motifs[theme]!.forEach((note,i)=>{
        const start = ctx.currentTime+.1+i*tempo
        for (const harmonic of [1,2,3]) {
          const tone = ctx.createOscillator(), envelope = ctx.createGain()
          tone.type = theme==='hostile' ? 'triangle' : 'sine'
          tone.frequency.value = 220*2**(note/12)*harmonic
          envelope.gain.setValueAtTime(0,start)
          envelope.gain.linearRampToValueAtTime(.42/(harmonic*harmonic),start+.035)
          envelope.gain.exponentialRampToValueAtTime(.0001,start+tempo*2.7)
          tone.connect(envelope).connect(bus)
          tone.start(start)
          tone.stop(start+tempo*2.8)
        }
      })
      timer=window.setTimeout(phrase,theme==='fete'?8000:16000)
    }
    phrase()
  }
  return {play,stop,dispose(){stop();void audio?.close().catch(()=>{})}}
}
