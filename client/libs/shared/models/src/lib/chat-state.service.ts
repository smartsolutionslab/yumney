import { Injectable, signal } from '@angular/core';
import type { ChatAction, ChatMessage, ChatRecipeSuggestion } from '@yumney/shared/chat-api';

@Injectable({ providedIn: 'root' })
export class ChatStateService {
  readonly isOpen = signal(false);
  readonly messages = signal<ChatMessage[]>([]);
  readonly isThinking = signal(false);

  // The latest answer. Kept here because it can arrive after the panel was closed.
  readonly suggestions = signal<ChatRecipeSuggestion[]>([]);
  readonly actions = signal<ChatAction[]>([]);
  readonly lastReply = signal('');
  readonly error = signal<string | null>(null);

  open(): void {
    this.isOpen.set(true);
  }

  close(): void {
    this.isOpen.set(false);
  }

  toggle(): void {
    this.isOpen.update((open) => !open);
  }

  addMessage(message: ChatMessage): void {
    this.messages.update((list) => [...list, message]);
  }

  setThinking(value: boolean): void {
    this.isThinking.set(value);
  }

  clear(): void {
    this.messages.set([]);
    this.suggestions.set([]);
    this.actions.set([]);
    this.lastReply.set('');
    this.error.set(null);
  }
}
