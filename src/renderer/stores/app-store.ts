/** Estado global ligero (sin librerías): tema + conexión + navegación. */
import { useEffect, useState } from 'react';

export type Page = 'inicio' | 'conexiones' | 'catalogo' | `consulta:${string}`;

const listeners = new Set<() => void>();
let state = {
  page: 'inicio' as Page,
  theme: (localStorage.getItem('dx-theme') ?? 'dark') as 'dark' | 'light',
};

function emit(): void {
  listeners.forEach((l) => l());
  if (state.theme === 'dark') {
    document.documentElement.removeAttribute('data-theme');
  } else {
    document.documentElement.setAttribute('data-theme', 'light');
  }
  localStorage.setItem('dx-theme', state.theme);
}

export function useDxState(): typeof state {
  const [, force] = useState(0);
  useEffect(() => {
    const l = () => force((n) => n + 1);
    listeners.add(l);
    return () => { listeners.delete(l); };
  }, []);
  return state;
}

export const navigate = {
  to: (p: Page) => { state = { ...state, page: p }; emit(); },
  toggleTheme: () => { state = { ...state, theme: state.theme === 'dark' ? 'light' : 'dark' }; emit(); },
};
