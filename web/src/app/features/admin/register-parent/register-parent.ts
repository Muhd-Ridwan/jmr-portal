import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import {
  NewChild,
  RegisterResult,
  ServiceType,
  NewChildService,
} from '../../../core/parents/parent.model';
import { ParentService } from '../../../core/parents/parent.service';
import { Button } from '../../../shared/ui/button/button';
import { FormField } from '../../../shared/ui/form-field/form-field';

type Step = 1 | 2 | 3 | 4;

const MESSAGES: Record<Exclude<RegisterResult, 'success'>, string> = {
  phone_taken: 'That phone number is already registered. Go back to change it',
  email_taken: 'That email is already registered. Go back to change it.',
  invalid_phone: 'That phone number does not look right. Go back and check it.',
  invalid_details: 'Some details are not right. Go back and check them.',
  signed_out: 'You have been signed out. Please sign in again.',
  unavailable: 'We could not save just now. Please try again in a moment.',
};

@Component({
  selector: 'app-register-parent',
  imports: [ReactiveFormsModule, RouterLink, CurrencyPipe, DatePipe, Button, FormField],
  templateUrl: './register-parent.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RegisterParent {
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly parents = inject(ParentService);

  protected readonly step = signal<Step>(1);
  protected readonly submitted = signal(false);
  protected readonly busy = signal(false);
  protected readonly message = signal('');
  protected readonly loadError = signal('');
  protected readonly services = signal<ServiceType[]>([]);
  protected readonly children = signal<NewChild[]>([]);
  protected readonly selected = signal<NewChildService[]>([]);

  // ONLY FOR SHOWING MONTHS NAMES ON SCREEN
  protected readonly thisMonth = new Date();
  protected readonly nextMonth = new Date(
    this.thisMonth.getFullYear(),
    this.thisMonth.getMonth() + 1,
    1,
  );

  protected readonly parentForm = this.fb.group({
    name: ['', [Validators.required, Validators.pattern(/\S/)]],
    phone: ['', [Validators.required, Validators.pattern(/^\+?[\d\s\-()]{9,20}$/)]],
    email: ['', [Validators.email]],
    address: [''],
  });

  protected readonly childForm = this.fb.group({
    name: ['', [Validators.required, Validators.pattern(/\S/)]],
    dateOfBirth: [''],
  });

  constructor() {
    this.parents.getServiceTypes().then(
      (services) => this.services.set(services),
      () => this.loadError.set('We could not load the services. Please refresh the page.'),
    );
  }

  protected get nameError(): string {
    return this.submitted() && this.parentForm.controls.name.invalid
      ? "Please type the parent's name"
      : '';
  }
  protected get phoneError(): string {
    return this.submitted() && this.parentForm.controls.phone.invalid
      ? 'Please type a phone number, for example 012-345 6789.'
      : '';
  }

  protected get emailError(): string {
    return this.submitted() && this.parentForm.controls.email.invalid
      ? 'This email does not look right.'
      : '';
  }

  protected get childNameError(): string {
    return this.submitted() && this.childForm.controls.name.invalid
      ? 'Please type the child’s name.'
      : '';
  }

  protected get serviceError(): string {
    return this.submitted() && this.selected().length === 0
      ? 'Please tick at least one service.'
      : '';
  }

  protected toChildren(): void {
    this.submitted.set(true);
    if (this.parentForm.invalid) return;
    this.goTo(2);
  }

  protected isSelected(id: number): boolean {
    return this.selected().some((s) => s.serviceTypeId === id);
  }

  protected startsThisMonth(id: number): boolean {
    return this.selected().find((s) => s.serviceTypeId === id)?.startsThisMonth ?? false;
  }

  protected toggleService(id: number): void {
    if (this.isSelected(id)) {
      this.selected.update((list) => list.filter((s) => s.serviceTypeId !== id));
      return;
    }

    const group = this.groupOf(id);
    this.selected.update((list) => [
      ...list.filter((s) => group === null || this.groupOf(s.serviceTypeId) !== group),
      { serviceTypeId: id, startsThisMonth: false },
    ]);
  }

  private groupOf(id: number): string | null {
    return this.services().find((service) => service.id === id)?.exclusiveGroup ?? null;
  }

  protected setStart(id: number, thisMonth: boolean): void {
    this.selected.update((list) =>
      list.map((s) => (s.serviceTypeId === id ? { ...s, startsThisMonth: thisMonth } : s)),
    );
  }

  protected addChild(): boolean {
    this.submitted.set(true);
    if (this.childForm.invalid || this.selected().length === 0) return false;

    const { name, dateOfBirth } = this.childForm.getRawValue();
    this.children.update((list) => [
      ...list,
      { name: name.trim(), dateOfBirth: dateOfBirth || null, services: this.selected() },
    ]);
    this.clearChild();
    return true;
  }

  protected removeChild(index: number): void {
    this.children.update((list) => list.filter((_, i) => i !== index));
  }

  protected toCheck(): void {
    // Don't lose a child who was typed in but not added yet.
    const { name, dateOfBirth } = this.childForm.getRawValue();
    const typing = name || dateOfBirth || this.selected().length > 0;
    if (typing && !this.addChild()) return;
    this.goTo(3);
  }

  protected async save(): Promise<void> {
    if (this.busy()) return;
    this.busy.set(true);
    this.message.set('');

    const { name, phone, email, address } = this.parentForm.getRawValue();
    const result = await this.parents.register({
      name: name.trim(),
      phone: phone.trim(),
      email: email || null,
      address: address.trim() || null,
      children: this.children(),
    });
    this.busy.set(false);

    if (result === 'success') this.goTo(4);
    else this.message.set(MESSAGES[result]);
  }

  protected serviceName(id: number): string {
    return this.services().find((service) => service.id === id)?.name ?? '';
  }

  protected startMonth(thisMonth: boolean): Date {
    return thisMonth ? this.thisMonth : this.nextMonth;
  }

  protected registerAnother(): void {
    this.parentForm.reset();
    this.children.set([]);
    this.clearChild();
    this.goTo(1);
  }

  protected goTo(step: Step): void {
    this.submitted.set(false);
    this.message.set('');
    this.step.set(step);
    window.scrollTo(0, 0);
  }

  private clearChild(): void {
    this.childForm.reset();
    this.selected.set([]);
    this.submitted.set(false);
  }
}
