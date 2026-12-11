import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink, RouterOutlet, Router } from '@angular/router';
import { LucideHouse, LucideLogOut } from '@lucide/angular';
import { AuthService } from '../../../core/auth/auth.service';
import { Button } from '../../ui/button/button';

@Component({
  selector: 'app-admin-layout',
  imports: [RouterLink, RouterOutlet, Button, LucideHouse, LucideLogOut],
  templateUrl: './admin-layout.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminLayout {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  protected async signOut(): Promise<void> {
    await this.auth.logout();
    await this.router.navigateByUrl('/admin/sign-in');
  }
}
