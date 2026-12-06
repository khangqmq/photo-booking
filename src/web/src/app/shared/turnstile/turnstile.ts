import {
  AfterViewInit,
  Component,
  ElementRef,
  EventEmitter,
  OnDestroy,
  Output,
  ViewChild,
} from '@angular/core';

interface TurnstileOptions {
  sitekey: string;
  callback: (token: string) => void;
  'expired-callback': () => void;
  'error-callback': () => void;
}

interface TurnstileApi {
  render(
    container: HTMLElement,
    options: TurnstileOptions
  ): string;

  reset(widgetId: string): void;
  remove(widgetId: string): void;
}

declare global {
  interface Window {
    turnstile?: TurnstileApi;
  }
}

@Component({
  selector: 'app-turnstile',
  standalone: true,
  template: `<div #container></div>`,
})
export class TurnstileWidget
  implements AfterViewInit, OnDestroy {
  @Output() tokenChange = new EventEmitter<string>();

  @ViewChild('container', { static: true })
  container!: ElementRef<HTMLDivElement>;

  private widgetId?: string;
  private pollId?: number;

  ngAfterViewInit(): void {
    this.pollId = window.setInterval(() => {
      if (!window.turnstile) {
        return;
      }

      if (this.pollId !== undefined) {
        window.clearInterval(this.pollId);
        this.pollId = undefined;
      }

      this.widgetId = window.turnstile.render(
        this.container.nativeElement,
        {
          // Chỉ dùng Site Key test trên localhost
          sitekey: window.location.hostname === 'localhost'
            || window.location.hostname === '127.0.0.1'
            ? '1x00000000000000000000AA'
            : '0x4AAAAAAGZqwl65mYTKuSB_',

          callback: (token: string) => {
            this.tokenChange.emit(token);
          },

          'expired-callback': () => {
            this.tokenChange.emit('');
          },

          'error-callback': () => {
            this.tokenChange.emit('');
          },
        }
      );
    }, 150);
  }

  reset(): void {
    this.tokenChange.emit('');

    if (this.widgetId) {
      window.turnstile?.reset(this.widgetId);
    }
  }

  ngOnDestroy(): void {
    if (this.pollId !== undefined) {
      window.clearInterval(this.pollId);
    }

    if (this.widgetId) {
      window.turnstile?.remove(this.widgetId);
    }
  }
}