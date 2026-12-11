import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink, RouterOutlet } from '@angular/router';
import { LucideHouse, LucideLogOut } from '@lucide/angular';
import { Button } from '../../ui/button/button';

@Component({
  selector: 'app-admin-layout',
  imports: [RouterLink, RouterOutlet, Button, LucideHouse, LucideLogOut],
  templateUrl: './admin-layout.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminLayout {}
