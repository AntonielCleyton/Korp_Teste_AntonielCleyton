import { Routes } from '@angular/router';
import { Produtos } from './pages/produtos/produtos';
import { NotasFiscais } from './pages/notas-fiscais/notas-fiscais';

export const routes: Routes = [
  { path: '', redirectTo: 'produtos', pathMatch: 'full' },
  { path: 'produtos', component: Produtos, title: 'Produtos' },
  { path: 'notas-fiscais', component: NotasFiscais, title: 'Notas Fiscais' }
];