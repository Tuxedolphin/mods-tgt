import { get, writable } from "svelte/store";

export type ToastKind = "success" | "error" | "info";

export interface ToastAction {
  label: string;
  run: () => void;
}

export interface Toast {
  id: number;
  kind: ToastKind;
  message: string;
  action?: ToastAction;
}

// Errors stay until dismissed so there's time to read them (WCAG 2.2.1); the rest go on their own
const DISMISS_AFTER_MS: Partial<Record<ToastKind, number>> = {
  success: 4000,
  info: 5000,
};

let nextId = 0;
export const toasts = writable<Toast[]>([]);

interface Timer {
  remaining: number;
  startedAt: number;
  handle?: ReturnType<typeof setTimeout>;
}
const timers = new Map<number, Timer>();
let paused = false;

function startTimer(id: number, timer: Timer) {
  timer.startedAt = Date.now();
  timer.handle = setTimeout(() => dismissToast(id), timer.remaining);
}

export function dismissToast(id: number) {
  clearTimeout(timers.get(id)?.handle);
  timers.delete(id);
  toasts.update((all) => all.filter((toast) => toast.id !== id));
}

/** Holds every toast in place while someone is reading or using one. */
export function pauseToasts() {
  if (paused) return;
  paused = true;
  for (const timer of timers.values()) {
    clearTimeout(timer.handle);
    timer.remaining -= Date.now() - timer.startedAt;
  }
}

export function resumeToasts() {
  if (!paused) return;
  paused = false;
  for (const [id, timer] of timers) startTimer(id, timer);
}

function show(kind: ToastKind, message: string, action?: ToastAction) {
  // The same message twice, e.g. from two failed requests, would only push others off screen.
  // Each action undoes something different, so those all stay
  if (
    !action &&
    get(toasts).some((t) => t.kind === kind && t.message === message)
  ) {
    return;
  }
  const id = nextId++;
  toasts.update((all) => [...all, { id, kind, message, action }]);
  // An action needs time to be found and used, so its toast stays twice as long
  const after =
    DISMISS_AFTER_MS[kind] && DISMISS_AFTER_MS[kind] * (action ? 2 : 1);
  if (after === undefined) return;
  const timer: Timer = { remaining: after, startedAt: 0 };
  timers.set(id, timer);
  if (!paused) startTimer(id, timer);
}

export const notify = {
  success: (message: string) => show("success", message),
  error: (message: string) => show("error", message),
  info: (message: string, action?: ToastAction) =>
    show("info", message, action),
};
