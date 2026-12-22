import {
  Component,
  ChangeDetectionStrategy,
  DestroyRef,
  ElementRef,
  inject,
  signal,
  viewChild,
  effect,
  AfterViewInit,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { TranslocoModule, TranslocoService } from '@jsverse/transloco';
import { LucideAngularModule } from 'lucide-angular';
import { type ChatAction } from '@yumney/shared/chat-api';
import {
  ChatHintService,
  type ChatDispatchResult,
  ChatMessageDispatcher,
  ChatStateService,
  ROUTES,
  VoiceService,
} from '@yumney/shared/models';

@Component({
  selector: 'yn-chat-panel',
  imports: [FormsModule, RouterLink, TranslocoModule, LucideAngularModule],
  templateUrl: './chat-panel.component.html',
  styleUrl: './chat-panel.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ChatPanelComponent implements AfterViewInit {
  protected readonly ROUTES = ROUTES;

  protected state = inject(ChatStateService);
  protected hints = inject(ChatHintService);
  private dispatcher = inject(ChatMessageDispatcher);
  private router = inject(Router);
  protected voice = inject(VoiceService);
  private transloco = inject(TranslocoService);

  protected input = signal('');
  protected error = this.state.error;
  protected lastSuggestions = this.state.suggestions;
  protected lastActions = this.state.actions;
  protected lastAssistantMessage = this.state.lastReply;

  private isClosed = false;

  // Tracks whether the *currently pending* send originated from the mic so we
  // know whether to read the assistant reply aloud (US-361). Reset on typed
  // input / new mic capture, and re-checked in the chat response handler.
  protected lastInputWasVoice = signal(false);

  messagesContainer = viewChild<ElementRef<HTMLDivElement>>('messages');

  constructor() {
    effect(() => {
      this.state.messages();
      this.state.isThinking();
      queueMicrotask(() => this.scrollToBottom());
    });
    inject(DestroyRef).onDestroy(() => {
      this.isClosed = true;
      if (this.voice.isListening()) this.voice.stopListening();
    });
  }

  ngAfterViewInit(): void {
    this.scrollToBottom();
  }

  protected onClose(): void {
    this.state.close();
  }

  protected onInputChange(value: string): void {
    this.input.set(value);
    // Keyboard edits switch the conversation back to a "typed" interaction,
    // so the assistant reply won't be read aloud unless the user uses the
    // mic again.
    this.lastInputWasVoice.set(false);
  }

  protected onBackdropClick(): void {
    this.state.close();
  }

  protected onToggleMic(): void {
    if (this.voice.isListening()) {
      this.voice.stopListening();
      return;
    }
    this.voice.setLanguage(this.transloco.getActiveLang() as 'en' | 'de');
    this.error.set(null);
    this.voice.startListeningForTranscript(
      (transcript) => {
        const current = this.input();
        this.input.set(current ? `${current} ${transcript}`.trim() : transcript);
        this.lastInputWasVoice.set(true);
        // A successful transcript clears any prior "didn't catch that" hint
        // from an earlier attempt.
        this.error.set(null);
      },
      () => {
        // TC-360-05: the browser auto-stopped on silence without ever
        // capturing speech. Surface a hint so the user knows the mic
        // closed and isn't waiting for an invisible recognition session.
        this.error.set('chat.errors.noSpeech');
      },
    );
  }

  protected onToggleMute(): void {
    this.voice.setMuted(!this.voice.muted());
  }

  protected onReplayLast(): void {
    const reply = this.lastAssistantMessage();
    if (!reply) return;
    this.voice.setLanguage(this.transloco.getActiveLang() as 'en' | 'de');
    this.voice.speak(reply);
  }

  protected onSend(): void {
    const message = this.input().trim();
    if (!message || this.state.isThinking()) return;

    if (!navigator.onLine) {
      this.error.set('chat.errors.offline');
      return;
    }

    this.error.set(null);
    this.input.set('');
    this.state.addMessage({ role: 'user', content: message });
    this.state.setThinking(true);

    const history = this.state.messages().slice(0, -1);
    const speakReply = this.lastInputWasVoice();

    // Deliberately not cancelled when the panel closes: the answer goes into
    // ChatStateService and is there when the user opens the chat again.
    this.dispatcher.dispatch(message, history).subscribe({
      next: (result) => this.applyDispatchResult(result, speakReply && !this.isClosed),
      error: (err) => this.handleError(err),
    });
  }

  private applyDispatchResult(result: ChatDispatchResult, speakReply: boolean): void {
    this.state.addMessage({ role: 'assistant', content: result.reply });
    this.lastSuggestions.set(result.suggestions);
    this.lastActions.set(result.actions);
    this.lastAssistantMessage.set(result.reply);
    this.state.setThinking(false);
    if (speakReply) {
      this.voice.setLanguage(this.transloco.getActiveLang() as 'en' | 'de');
      this.voice.speak(result.reply);
    }
    this.lastInputWasVoice.set(false);
  }

  private handleError(err: { status?: number }): void {
    this.state.setThinking(false);
    if (err?.status === 0 || !navigator.onLine) {
      this.error.set('chat.errors.offline');
    } else {
      this.error.set('chat.errors.failed');
    }
  }

  protected onClear(): void {
    this.state.clear();
  }

  protected onActionClick(action: ChatAction): void {
    const route = this.routeForAction(action);
    if (!route) return;
    void this.router.navigate([route]);
    this.state.close();
  }

  protected actionLabelKey(action: ChatAction): string {
    if (action.type === 'openRecipe') return 'chat.actions.openRecipe';
    if (action.type === 'startCookMode') return 'chat.actions.startCooking';
    switch (action.route) {
      case '/shopping':
        return 'chat.actions.openShopping';
      case '/meal-planner':
        return 'chat.actions.openMealPlanner';
      case '/recipes':
        return 'chat.actions.openRecipes';
      case '/account':
        return 'chat.actions.openSettings';
      default:
        return 'chat.actions.navigate';
    }
  }

  private routeForAction(action: ChatAction): string | null {
    if (action.type === 'navigate') return action.route ?? null;
    if (!action.recipeIdentifier) return null;
    if (action.type === 'openRecipe') return ROUTES.recipes.detail(action.recipeIdentifier);
    if (action.type === 'startCookMode') return ROUTES.recipes.cook(action.recipeIdentifier);
    return null;
  }

  protected onKeydown(event: KeyboardEvent): void {
    if (event.key === 'Enter' && !event.shiftKey) {
      event.preventDefault();
      this.onSend();
    }
  }

  protected onSuggestionClick(): void {
    this.state.close();
  }

  private scrollToBottom(): void {
    const el = this.messagesContainer()?.nativeElement;
    if (el) {
      el.scrollTop = el.scrollHeight;
    }
  }
}
