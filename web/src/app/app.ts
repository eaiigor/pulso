import { Component, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { AvisosComponent } from './core/avisos';
import { ServidorService } from './core/servidor.service';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, AvisosComponent],
  template: '<router-outlet /><app-avisos />',
})
export class App {
  constructor() {
    // Começa a acordar a API assim que o site abre, antes mesmo do login.
    inject(ServidorService).acordar();
  }
}
