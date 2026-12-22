// @vitest-environment jsdom
import { createPinia } from 'pinia';
import { flushPromises, mount, type VueWrapper } from '@vue/test-utils';
import { nextTick } from 'vue';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import CampScene from './CampScene.vue';
import TemplePreview from '../temple/TemplePreview.vue';
import CampDialogueText from './CampDialogueText.vue';
import { basile, height, people, width } from './camp';
import { southAdvice } from './campQuest';

const fixture = vi.hoisted(() => ({
  account: vi.fn(), token: vi.fn<() => string | null>(),
  prepare: vi.fn<(images: HTMLImageElement[], signal: AbortSignal) => Promise<void>>(),
}));
vi.mock('../account/authSession', async original => ({
  ...(await original<typeof import('../account/authSession')>()),
  getAccessToken: fixture.token,
}));
vi.mock('../account/selectedCharacter', () => ({ getSelectedCharacterId: () => 'hero' }));
vi.mock('../../shared/api/playerApi', async original => ({
  ...(await original<typeof import('../../shared/api/playerApi')>()),
  playerApi: { getAccount: fixture.account },
}));
vi.mock('./prepareCampImages', () => ({ prepareCampImages: fixture.prepare }));
vi.mock('../locomotion/actor', async original => ({
  ...(await original<typeof import('../locomotion/actor')>()),
  explorationSheetImages: () => [],
}));

const frames = new Map<number, FrameRequestCallback>();
let frameId = 0, clock = 0;
const media = new EventTarget() as EventTarget & { matches: boolean };
const mounted: VueWrapper[] = [];
const paintCalls = {
  clearRect: vi.fn(), setTransform: vi.fn(), drawImage: vi.fn(), fill: vi.fn(),
};
const noOp=()=>undefined;
const context = {
  ...paintCalls, save:noOp, restore:noOp, translate:noOp, scale:noOp, rotate:noOp,
  beginPath:noOp, closePath:noOp, moveTo:noOp, lineTo:noOp, rect:noOp, clip:noOp,
  bezierCurveTo:noOp, quadraticCurveTo:noOp, fillRect:noOp, resetTransform:noOp,
  arc:noOp, ellipse:noOp, stroke:noOp,
  createRadialGradient:()=>({addColorStop:noOp}),
} as unknown as CanvasRenderingContext2D;
let resize: ResizeObserverCallback | undefined;
let probeWidth = 320;
let measureText: (el: HTMLElement) => number;

const savedDialog = Object.getOwnPropertyDescriptors(HTMLDialogElement.prototype);
const groundBox = {x: 0,y:0,left:0,top:0,right:width,bottom:height,width,height,toJSON:()=>({})};

function renderScene(component: typeof CampScene | typeof TemplePreview, graphics = false) {
  const wrapper = mount(component, {
    attachTo: document.body,
    global: {
      plugins: [createPinia()],
      stubs: { WalkingFigure: !graphics, PaintedAtmosphere: !graphics, PaintedScenery: !graphics, ExplorerNotebook: true, DepthInspector: true },
    },
  });
  mounted.push(wrapper);
  return wrapper;
}
async function runFrames(count: number, milliseconds=100) {
  for (let i=0;i<count;i++) {
    clock+=milliseconds;
    const pending=[...frames.values()];
    frames.clear();
    for(const frame of pending) frame(clock);
  }
  await flushPromises();
}
const keyboard = (key:string,type='keydown') => window.dispatchEvent(new KeyboardEvent(type,{key,cancelable:true}));
function textButton(wrapper:VueWrapper,text:string) {
  const button=wrapper.findAll('button').find(node=>node.text().includes(text));
  if(!button) throw new Error('Missing button: '+text);
  return button;
}
function dialogue(wrapper:VueWrapper) { return wrapper.get('dialog[open]:not([aria-label="Menu du prologue"])'); }
async function finish(wrapper:VueWrapper) {
  for(let i=0;i<32 && wrapper.find('dialog[open]:not([aria-label="Menu du prologue"])').exists();i++) {
    const current=dialogue(wrapper);
    const advance=current.find('.speech-advance');
    if(advance.exists()) await advance.trigger('click');
    else await textButton(current,'Fermer').trigger('click');
    await flushPromises();
  }
  expect(wrapper.find('dialog[open]:not([aria-label="Menu du prologue"])').exists()).toBe(false);
}
async function visitCamp(wrapper:VueWrapper,label:string,time=90) {
  await wrapper.get('button[aria-label="'+label+'"]').trigger('click');
  await runFrames(time);
}
beforeEach(()=>{
  frameId=clock=0;
  media.matches=true;
  fixture.account.mockReset().mockResolvedValue({characters:[{id:'hero',displayName:'Alix'}]});
  fixture.token.mockReset().mockReturnValue('fixture-token');
  fixture.prepare.mockReset().mockResolvedValue();
  vi.spyOn(performance,'now').mockImplementation(()=>clock);
  vi.stubGlobal('matchMedia',()=>media);
  vi.stubGlobal('requestAnimationFrame',(fn:FrameRequestCallback)=>{frames.set(++frameId,fn); return frameId;});
  vi.stubGlobal('cancelAnimationFrame',(id:number)=>frames.delete(id));
  resize=undefined;
  probeWidth=320;
  measureText=()=>0;
  Object.values(paintCalls).forEach(mock=>mock.mockClear());
  vi.stubGlobal('ResizeObserver',class {
    constructor(callback:ResizeObserverCallback){resize=callback;}
    observe(){}
    disconnect(){}
  });
  vi.spyOn(HTMLCanvasElement.prototype,'getContext').mockReturnValue(context);
  vi.spyOn(HTMLImageElement.prototype,'naturalWidth','get').mockReturnValue(512);
  vi.spyOn(HTMLImageElement.prototype,'naturalHeight','get').mockReturnValue(512);
  const computedStyle = window.getComputedStyle.bind(window);
  vi.spyOn(window,'getComputedStyle').mockImplementation((element,pseudo)=>{
    const style=computedStyle(element,pseudo);
    if(element.classList.contains('probe')) style.lineHeight='20px';
    return style;
  });
  vi.spyOn(HTMLElement.prototype,'clientWidth','get').mockImplementation(()=>probeWidth);
  vi.spyOn(HTMLElement.prototype,'scrollHeight','get').mockImplementation(function(this:HTMLElement){return measureText(this);});
  vi.spyOn(HTMLElement.prototype,'getBoundingClientRect').mockReturnValue(groundBox);
  Object.defineProperties(HTMLDialogElement.prototype,{
    showModal:{configurable:true,value(this:HTMLDialogElement){this.open=true;}},
    close:{configurable:true,value(this:HTMLDialogElement){this.open=false;this.dispatchEvent(new Event('close'));}},
  });
});
afterEach(()=>{
  for(const wrapper of mounted.splice(0)) wrapper.unmount();
  expect(frames.size).toBe(0);
  for(const key of ['showModal','close'] as const) {
    Reflect.deleteProperty(HTMLDialogElement.prototype,key);
    if(savedDialog[key]) Object.defineProperty(HTMLDialogElement.prototype,key,savedDialog[key]!);
  }
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

it('loads the Camp before enabling camera input and pauses movement during the prologue menu',async()=>{
  let ready!:()=>void;
  fixture.prepare.mockReturnValue(new Promise<void>(resolve=>{ready=resolve;}));
  const w=renderScene(CampScene), stage=w.get('.stage'), world=w.get('.world');
  expect(stage.attributes('aria-busy')).toBe('true');
  keyboard('v');
  expect(stage.attributes('data-view')).toBe('wide');
  ready();
  await flushPromises();
  expect(stage.attributes('aria-busy')).toBe('false');
  await world.trigger('keydown',{key:'v'});
  expect(stage.attributes('data-view')).toBe('follow');
  expect(w.findAll('[aria-label="Cristal doré"]')).toHaveLength(2);
  keyboard('v'); await nextTick();
  expect(w.findAll('[aria-label="Cristal doré"]')).toHaveLength(0);
  const position=()=>w.get('[data-hero="porteur"]').attributes('style');
  const start=position();
  keyboard('ArrowLeft'); await runFrames(4); keyboard('ArrowLeft','keyup');
  expect(position()).not.toBe(start);
  const paused=position();
  await textButton(w,'Menu').trigger('click');
  keyboard('ArrowRight'); await runFrames(5);
  expect(position()).toBe(paused);
  await textButton(w.get('dialog[aria-label="Menu du prologue"]'),'Reprendre').trigger('click');
  keyboard('ArrowRight'); await runFrames(3);
  window.dispatchEvent(new Event('blur')); keyboard('ArrowRight','keyup');
  expect(position()).not.toBe(paused);
  await textButton(w,'Menu').trigger('click');
  await textButton(w.get('dialog[aria-label="Menu du prologue"]'),'Retour au menu').trigger('click');
  expect(w.emitted('leave')).toHaveLength(1);
});

it('keeps the objective until the briefing ends, then recruits the group and permits entering the Temple',async()=>{
  const w=renderScene(CampScene);
  await flushPromises();
  expect(w.get('footer').text()).toContain('Découvrez la zone');
  const basileButton=w.get('[data-person="basile"]');
  await basileButton.trigger('pointerenter');
  expect(w.get('.actor-hint').text()).toBe(basile.name);
  await basileButton.trigger('pointerleave');
  expect(w.find('.actor-hint').exists()).toBe(false);
  await visitCamp(w,'Rejoindre Mina Rastre');
  expect(dialogue(w).text()).toContain('Mina');
  await finish(w);
  expect(w.get('output').text()).toMatch(/1 \/ 4/);
  await visitCamp(w,'Rejoindre Hizumi Mastore');
  expect(w.text()).toContain('Parlez au Maître d’œuvre Basile.');
  await visitCamp(w,'Voir '+basile.name);
  expect(dialogue(w).text()).toContain('Alix');
  await dialogue(w).trigger('keydown',{key:'Escape'});
  expect(w.get('footer').text()).toContain('Découvrez la zone');
  await visitCamp(w,'Voir '+basile.name);
  await finish(w);
  expect(w.get('footer').text()).toContain('Recrutez Hizumi');
  await visitCamp(w,'Rejoindre Hizumi Mastore');
  await finish(w);
  expect(w.get('output').text()).toMatch(/2 \/ 4/);
  expect(w.text()).toContain('Hizumi a rejoint le groupe');
  await visitCamp(w,'Rejoindre Mina Rastre');
  expect(w.get('output').text()).toMatch(/4 \/ 4/);
  await visitCamp(w,'Voir '+basile.name);
  await finish(w);
  await w.get('footer button').trigger('click');
  await runFrames(90);
  expect(dialogue(w).attributes('aria-label')).toBe('Les ruines');
  expect(w.findAll('.hero')).toHaveLength(4);
  await textButton(dialogue(w),'Entrer dans le temple').trigger('click');
  expect(w.emitted('enter')).toHaveLength(1);
});

it('intercepts a click on the southern exit without advancing the main quest',async()=>{
  fixture.account.mockRejectedValue(new Error('Hors ligne'));
  const w=renderScene(CampScene);
  await flushPromises();
  await w.get('.world').trigger('click',{clientX:145,clientY:880});
  await runFrames(40);
  expect(dialogue(w).attributes('aria-label')).toBe(people[0].name);
  expect(dialogue(w).text()).toContain(southAdvice[0]);
  expect(w.find('.quest-notes--highlighted').exists()).toBe(true);
  await finish(w);
  expect(w.get('footer').text()).toContain('Découvrez la zone');
  expect(w.text()).toMatch(/Appuyez sur/);
  expect(w.emitted('enter')).toBeUndefined();
});

it('walks to the Temple inscription, rejects a wrong choice and opens the door only for the crescent',async()=>{
  const w=renderScene(TemplePreview);
  const stage=w.get('.stage'), world=w.get('.world');
  const start=w.get('[data-hero="porteur"]').attributes('style');
  await world.trigger('keydown',{key:'ArrowRight'});
  await runFrames(6);
  expect(w.get('[data-hero="porteur"]').attributes('style')).not.toBe(start);
  keyboard('v'); await nextTick();
  expect(stage.attributes('data-view')).toBe('follow');
  keyboard('v'); await nextTick();
  expect(stage.attributes('data-view')).toBe('wide');
  await w.get('[aria-label="Examiner la porte"]').trigger('click');
  await runFrames(85);
  expect(dialogue(w).text()).toContain('Il manque un repère');
  expect(w.findAll('.hero')).toHaveLength(4);
  await dialogue(w).trigger('cancel');
  expect(w.findAll('.hero')).toHaveLength(1);
  await w.get('footer button').trigger('click');
  await runFrames(85);
  expect(dialogue(w).text()).toContain('Sous l’étoile, un croissant');
  await dialogue(w).trigger('cancel');
  await w.get('footer button').trigger('click');
  await runFrames(85);
  await textButton(dialogue(w),'Soleil').trigger('click');
  expect(dialogue(w).text()).toContain('La porte ne réagit pas.');
  expect(stage.attributes('data-door-open')).toBe('false');
  await textButton(dialogue(w),'Croissant').trigger('click');
  expect(stage.attributes('data-door-open')).toBe('true');
  await w.get('footer button').trigger('click');
  await runFrames(85);
  expect(w.get('.terminal').text()).toContain('Porte franchie');
  await textButton(w.get('.terminal'),'Retour au menu').trigger('click');
  expect(w.emitted('leave')).toHaveLength(1);
});

it('renders the Camp lighting and sprites, then culls only scenery outside the close view',async()=>{
  media.matches=false;
  fixture.token.mockReturnValue(null);
  const w=renderScene(CampScene,true);
  await flushPromises();
  await runFrames(4);
  expect(fixture.account).not.toHaveBeenCalled();
  expect(w.findAll('[data-scenery]')).toHaveLength(205);
  expect(w.findAll('[data-layer="lights"] .glow').length).toBeGreaterThan(0);
  expect(paintCalls.drawImage).toHaveBeenCalled();
  expect(paintCalls.fill).toHaveBeenCalled();
  const far=w.get('[data-scenery="camp-kit/barriere-contrebas"]');
  expect(far.isVisible()).toBe(true);
  keyboard('v');
  await runFrames(12);
  expect(w.get('.stage').attributes('data-view')).toBe('follow');
  expect(far.isVisible()).toBe(false);
  expect(w.get('[data-layer=ground]').isVisible()).toBe(true);
  media.matches=true;
  const event=new Event('change');
  Object.defineProperty(event,'matches',{value:true});
  media.dispatchEvent(event);
  await runFrames(2);
  expect(paintCalls.clearRect).toHaveBeenCalled();
});

it('keeps pages readable on resize and only advances after the current line is revealed',async()=>{
  media.matches=false;
  measureText=el=>(el.textContent?.length??0)>27?100:40;
  const w = mount(CampDialogueText,{props:{text:'Le premier passage est sombre. On distingue une porte au fond.'},
    slots:{ default:'<template #default="{ advance, typing }"><button @click="advance">{{typing ? "Révéler" : "Suivant"}}</button></template>' }});
  mounted.push(w);
  await flushPromises();
  expect(Number(w.get('.camp-dialogue-text').attributes('data-pages'))).toBeGreaterThan(1);
  expect(w.get('button').text()).toBe('Révéler');
  await w.get('button').trigger('click');
  expect(w.get('button').text()).toBe('Suivant');
  await w.get('button').trigger('click');
  expect(w.get('.camp-dialogue-text').attributes('data-page')).toBe('2');
  resize?.([],{} as ResizeObserver);
  probeWidth=220;
  measureText=el=>(el.textContent?.length??0)>14?100:40;
  resize?.([],{} as ResizeObserver);
  await nextTick();
  expect(Number(w.get('.camp-dialogue-text').attributes('data-page'))).toBeGreaterThan(1);
  measureText=()=>0;
  await w.setProps({text:'Une nouvelle phrase.',line:1});
  await flushPromises();
  expect(w.get('.camp-dialogue-text').attributes('data-page')).toBe('1');
  expect(w.emitted('finish')).toBeUndefined();
  await w.get('button').trigger('click');
  await w.get('button').trigger('click');
  expect(w.emitted('finish')).toHaveLength(1);
});
