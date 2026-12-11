import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

type ButtonVariant = 'primary' | 'secondary' | 'danger';

const BASE =
  'inline-flex items-center justify-center gap-2 rounded-lg px-6 py-3 min-h-12 ' +
  'text-lg font-bold transition-colors ' +
  'focus-visible:outline-4 focus-visible:outline-offset-2 focus-visible:outline-white ' +
  'disabled:opacity-50 disabled:cursor-not-allowed';

const VARIANTS: Record<ButtonVariant, string> = {
  primary: 'bg-primary hover:bg-primary-dark text-white',
  secondary: 'bg-surface-raised hover:bg-primary-dark text-white border border-white/30',
  danger: 'bg-red-700 hover-bg-red-800 text-white',
};

@Component({
  selector: 'app-button',
  templateUrl: './button.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '[class.block]': 'fullWidth()',
    '[class.inline-block]': '!fullWidth()',
  },
})
export class Button {
  /**
   * Visible text. So button would not have icon only
   */
  readonly label = input.required<string>();
  /**
   * Optional for hover
   */
  readonly hint = input<string>();
  readonly variant = input<ButtonVariant>('primary');
  readonly type = input<'button' | 'submit'>('button');
  readonly disabled = input(false);
  readonly fullWidth = input(false);

  protected readonly classes = computed(
    () => `${BASE} ${VARIANTS[this.variant()]} ${this.fullWidth() ? 'w-full' : ''}`,
  );
}
