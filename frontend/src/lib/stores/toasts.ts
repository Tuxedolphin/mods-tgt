import { writable } from "svelte/store";

export type ToastKind = "success" | "error" | "info";

export interface Toast {
  id: number;
  kind: ToastKind;
  message: string;
}

const DISMISS_AFTER_MS: Record<ToastKind, number> = {
  success: 4000,
  info: 5000,
  // Errors stay longer so there is time to read what went wrong
  error: 8000,
};

let nextId = 0;
export const toasts = writable<Toast[]>([]);

export function dismissToast(id: number) {
  toasts.update((all) => all.filter((toast) => toast.id !== id));
}

function show(kind: ToastKind, message: string) {
  const id = nextId++;
  toasts.update((all) => [...all, { id, kind, message }]);
  setTimeout(() => dismissToast(id), DISMISS_AFTER_MS[kind]);
}

export const notify = {
  success: (message: string) => show("success", message),
  error: (message: string) => show("error", message),
  info: (message: string) => show("info", message),
};
