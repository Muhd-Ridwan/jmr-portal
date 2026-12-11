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

type Step = 1 | 2 | 3 | 4;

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

  protected sendCode(): void {
    this.submitted.set(true);
    if (this.identifierForm.invalid) return;

    this.goTo(2);
  }

  protected verifyCode(): void {
    this.submitted.set(true);
    if (this.codeForm.invalid) return;

    this.goTo(3);
  }

  protected savePassword(): void {
    this.submitted.set(true);
    if (this.passwordForm.invalid) return;

    this.goTo(4);
  }

  protected back(): void {
    this.goTo(1);
  }

  protected toggleShowPassword(): void {
    this.showPassword.update((visible) => !visible);
  }

  protected goToSignIn(): void {
    this.router.navigateByUrl('/home/sign-in');
  }

  private goTo(step: Step): void {
    this.submitted.set(false);
    this.step.set(step);
  }
}
