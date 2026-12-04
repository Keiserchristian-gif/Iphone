import './styles.css';
import { readFlags } from './render/backend';
import { createRenderer } from './render/createRenderer';
import { isPortrait } from './ui/orientation';

const flags = readFlags(location.search);
const canvas = document.getElementById('game') as HTMLCanvasElement;
const rotate = document.getElementById('rotate') as HTMLElement;

function layout(): void {
  rotate.hidden = !isPortrait(window.innerWidth, window.innerHeight);
}
window.addEventListener('resize', layout);
window.addEventListener('orientationchange', layout);
layout();

const { renderer, backend } = await createRenderer(canvas, { forceWebGL: flags.webgl });
document.documentElement.dataset.backend = backend;

function resize(): void {
  renderer.setSize(window.innerWidth, window.innerHeight, false);
}
window.addEventListener('resize', resize);
resize();
