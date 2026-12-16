import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { ActivationCode, ParentSummary } from '../../../core/parents/parent.model';
import { ParentService } from '../../../core/parents/parent.service';
import { Button } from '../../../shared/ui/button/button';
import { FormField } from '../../../shared/ui/form-field/form-field';
import { SkeletonCards } from '../../../shared/ui/skeleton-cards/skeleton-cards';

@Component({
  selector: 'app-find-parent',
  imports: [ReactiveFormsModule, RouterLink, Button, FormField, SkeletonCards],
  templateUrl: './find-parent.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FindParent {
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly parents = inject(ParentService);
  protected readonly title =
    inject(ActivatedRoute).snapshot.data['title'] ?? 'Find a parent or child';

  protected readonly results = signal<ParentSummary[]>([]);
  protected readonly loading = signal(false);
  protected readonly message = signal('');
  protected readonly issued = signal<{ parentId: number; code: ActivationCode } | null>(null);

  protected readonly form = this.fb.group({ text: [''] });

  constructor() {
    void this.search();
  }

  protected async search(): Promise<void> {
    this.loading.set(true);
    this.message.set('');
    this.issued.set(null);
    try {
      this.results.set(await this.parents.search(this.form.getRawValue().text.trim()));
    } catch {
      this.message.set('We could not search just now. Please try again.');
    } finally {
      this.loading.set(false);
    }
  }

  protected async createCode(parent: ParentSummary): Promise<void> {
    this.message.set('');
    try {
      const code = await this.parents.createActivationCode(parent.id);
      this.issued.set({ parentId: parent.id, code });
    } catch {
      this.message.set('We could not create a code. Please try again.');
    }
  }

  protected whatsAppLink(parent: ParentSummary, code: string): string {
    const number = (parent.phone ?? '').replace(/\D/g, '');
    const text =
      `Salam ${parent.name}, your JMR Portal activation code is ${code}. It lasts 24 hours. ` +
      `Open ${location.origin}/home/activate, enter your phone number, then this code.`;
    return `https://wa.me/${number}?text=${encodeURIComponent(text)}`;
  }
}
