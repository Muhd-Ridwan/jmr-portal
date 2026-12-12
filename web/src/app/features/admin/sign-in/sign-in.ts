import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ReactiveFormsModule, Validators, NonNullableFormBuilder } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { Button } from '../../../shared/ui/button/button';
import { AuthService } from '../../../core/auth/auth.service';
import { FormField } from '../../../shared/ui/form-field/form-field';

@Component({
  selector: 'app-sign-in',
  imports: [ReactiveFormsModule, Button, FormField, RouterLink],
  templateUrl: './sign-in.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SignIn {
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly router = inject(Router);
  private readonly auth = inject(AuthService);

  protected readonly showPassword = signal(false);
  protected readonly submitted = signal(false);
  protected readonly busy = signal(false);
  protected readonly message = signal('');

  protected readonly form = this.fb.group({
    identifier: ['', [Validators.required]],
    password: ['', [Validators.required]],
  });

  protected toggleShowPassword(): void {
    this.showPassword.update((visible) => !visible);
  }

  protected async submit(): Promise<void> {
    this.submitted.set(true);
    if (this.form.invalid || this.busy()) return;

    this.busy.set(true);
    this.message.set('');
    const result = await this.auth.login({ ...this.form.getRawValue(), portal: 'admin' });
    this.busy.set(false);

    switch (result.status) {
      case 'success':
        await this.router.navigateByUrl('/admin/dashboard');
        break;
      case 'invalid_credentials':
        this.message.set('That email, phone number or password is not correct.');
        break;
      case 'too_many_attempts':
        const minutes = Math.ceil(result.retryAfterSeconds / 60);
        this.message.set(`Too many tries. Please wait ${minutes} minute(s), then try again.`);
        break;
      default:
        this.message.set('We could not sign you in just now. Please try again in a moment.');
    }
  }
}
