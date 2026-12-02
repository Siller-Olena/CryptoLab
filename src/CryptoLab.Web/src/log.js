// Журнал HTTP-обміну для панелі (завдання 5): один запис = пара запит/відповідь.
let entries = [];
let nextId = 1;
const listeners = new Set();
const emit = () => listeners.forEach((l) => l());

export const subscribe = (l) => {
  listeners.add(l);
  return () => listeners.delete(l);
};
export const getEntries = () => entries;
export const clearLog = () => {
  entries = [];
  emit();
};

export function addEntry(entry) {
  const e = { id: nextId++, time: new Date(), ...entry };
  entries = [...entries, e];
  emit();
  return e.id;
}

export function patchEntry(id, patch) {
  entries = entries.map((e) => (e.id === id ? { ...e, ...patch } : e));
  emit();
}

// Секрети в журнал не потрапляють: токен замінюється на мітку
export const maskHeaders = (headers) => {
  const out = {};
  for (const [k, v] of Object.entries(headers)) {
    out[k] = k.toLowerCase() === "authorization" ? "Bearer [приховано]" : v;
  }
  return out;
};
