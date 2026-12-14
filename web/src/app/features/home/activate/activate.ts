import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import {
  AbstractControl,
  NonNullableFormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
  Validators,
} from '@angular/forms';
import { Router } from '@angular/router';
import { Button } from '../../../shared/ui/button/button';
import { FormField } from '../../../shared/ui/form-field/form-field';
import { ActivationResult, ActivationService } from '../../../core/auth/activation.service';

type Step = 1 | 2 | 3 | 4;

const MESSAGES: Record<Exclude<ActivationResult, 'ok'>, string> = {
  invalid_code: 'That code is not correct or has expired. Check it, or ask for a new one.',
  weak_password: 'Please choose a longer password.',
  too_many_attempts: 'Too many tries. Please wait a few minutes, then try again.',
  unavailable: 'We could not do that just now. Please try again in a moment.',
};

function passwordMatch(group: AbstractControl): ValidationErrors | null {
  const password = group.get('password')?.value;
  const confirm = group.get('confirm')?.value;
  return password === confirm ? null : { mismatch: true };
}

@Component({
  selector: 'app-activate',
  imports: [ReactiveFormsModule, Button, FormField],
  templateUrl: './activate.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Activate {
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly router = inject(Router);

  protected readonly step = signal<Step>(1);
  protected readonly submitted = signal(false);
  protected readonly showPassword = signal(false);
  protected readonly progress = computed(() => (Math.min(this.step(), 3) / 3) * 100);

  private readonly activation = inject(ActivationService);
  protected readonly busy = signal(false);
  protected readonly message = signal('');

  protected readonly identifierForm = this.fb.group({
    identifier: ['', [Validators.required]],
  });

  protected readonly codeForm = this.fb.group({
    code: ['', [Validators.required, Validators.pattern(/^\d{6}$/)]],
  });

  protected readonly passwordForm = this.fb.group(
    {
      password: ['', [Validators.required, Validators.minLength(8)]],
      confirm: ['', [Validators.required]],
    },
    { validators: passwordMatch },
  );

  protected get passwordError(): string {
    if (!this.submitted()) return '';
    const control = this.passwordForm.controls.password;
    if (control.hasError('required')) return 'Please choose a password.';
    if (control.hasError('minlength')) return 'Your password needs at least 8 characters.';
    return '';
  }

  protected get confirmError(): string {
    if (!this.submitted()) return '';
    if (this.passwordForm.controls.confirm.hasError('required')) {
      return 'Please type your password again.';
    }

    if (this.passwordForm.hasError('mismatch')) return 'The two password do not match.';
    return '';
  }

  protected async sendCode(): Promise<void> {
    this.submitted.set(true);
    if (this.identifierForm.invalid) return;

    await this.run(() => this.activation.requestCode(this.identifier), 2);
  }

  protected async verifyCode(): Promise<void> {
    this.submitted.set(true);
    if (this.codeForm.invalid) return;

    const { code } = this.codeForm.getRawValue();
    await this.run(() => this.activation.verify(this.identifier, code), 3);
  }

  protected async savePassword(): Promise<void> {
    this.submitted.set(true);
    if (this.passwordForm.invalid) return;

    const { code } = this.codeForm.getRawValue();
    const { password } = this.passwordForm.getRawValue();
    await this.run(() => this.activation.setPassword(this.identifier, code, password), 4);
  }

  protected back(): void {
    this.codeForm.reset();
    this.goTo(1);
  }

  private get identifier(): string {
    return this.identifierForm.controls.identifier.value.trim();
  }

  protected toggleShowPassword(): void {
    this.showPassword.update((visible) => !visible);
  }

  protected goToSignIn(): void {
    this.router.navigateByUrl('/home/sign-in');
  }

  private async run(call: () => Promise<ActivationResult>, next: Step): Promise<void> {
    if (this.busy()) return;
    this.busy.set(true);
    this.message.set('');
    const result = await call();
    this.busy.set(false);

    if (result === 'ok') this.goTo(next);
    else this.message.set(MESSAGES[result]);
  }

  private goTo(step: Step): void {
    this.submitted.set(false);
    this.message.set('');
    this.step.set(step);
  }
}
