import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { Button } from '../../../shared/ui/button/button';
import { FormField } from '../../../shared/ui/form-field/form-field';

@Component({
  selector: 'app-home-sign-in',
  imports: [ReactiveFormsModule, RouterLink, Button, FormField],
  templateUrl: './sign-in.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SignIn {
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly router = inject(Router);

  protected readonly showPassword = signal(false);
  protected readonly submitted = signal(false);

  protected readonly form = this.fb.group({
    identifier: ['', [Validators.required]],
    password: ['', [Validators.required]],
  });

  protected toggleShowPassword(): void {
    this.showPassword.update((visible) => !visible);
  }

  protected submit(): void {
    this.submitted.set(true);
    if (this.form.invalid) return;

    this.router.navigateByUrl('/home/my/dashboard');
  }
}
