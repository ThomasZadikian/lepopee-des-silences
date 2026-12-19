import { expect, it } from 'vitest'
import { dioramaResolution } from './dioramaResolution'

it('ignores stalls, bounds sustained downscaling and restores detail slowly',()=>{
  const sample=dioramaResolution(1)
  const frames=(n:number,ms:number)=>Array.from({length:n},()=>sample(ms)).filter(Boolean)
  expect(frames(11,100)).toEqual([])
  sample(2000)
  expect(frames(60,100)).toEqual([.75,.65])
  expect(frames(179,16)).toEqual([])
  expect(frames(600,16)).toEqual([.775,.9,1])
  expect(frames(100,33)).toEqual([])
})
