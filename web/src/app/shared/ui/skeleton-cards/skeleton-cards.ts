import { ChangeDetectionStrategy, Component } from '@angular/core';

@Component({
  selector: 'app-skeleton-cards',
  template: `
    <div role="status" class="space-y-4">
      <span class="sr-only">Loading</span>
      @for (card of cards; track card) {
        <div
          class="animate-pulse motion-reduce:animate-none bg-surface border border-surface-raised rounded-xl p-5 space-y-3"
          aria-hidden="true"
        >
          <div class="h-6 w-1/2 rounded bg-surface-raised"></div>
          <div class="h-5 w-1/3 rounded bg-surface-raised"></div>
          <div class="h-5 w-2/3 rounded bg-surface-raised"></div>
          <div class="h-12 w-56 rounded-lg bg-surface-raised"></div>
        </div>
      }
    </div>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SkeletonCards {
  protected readonly cards = [1, 2, 3];
}
