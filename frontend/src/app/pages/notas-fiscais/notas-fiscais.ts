import { Component, OnInit, inject, signal, viewChild } from '@angular/core';
import { FormBuilder, FormGroupDirective, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatTableModule } from '@angular/material/table';
import { finalize } from 'rxjs';
import { NotaFiscal } from '../../models/nota-fiscal';
import { Produto } from '../../models/produto';
import { mensagemDeErro } from '../../services/erro';
import { NotaFiscalService } from '../../services/nota-fiscal.service';
import { ProdutoService } from '../../services/produto.service';

@Component({
  selector: 'app-notas-fiscais',
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatCardModule,
    MatFormFieldModule,
    MatInputModule,
    MatProgressSpinnerModule,
    MatSelectModule,
    MatTableModule
  ],
  templateUrl: './notas-fiscais.html',
  styleUrl: './notas-fiscais.scss'
})
export class NotasFiscais implements OnInit {
  private readonly diretivaFormulario = viewChild.required(FormGroupDirective);
  private readonly notaService = inject(NotaFiscalService);
  private readonly produtoService = inject(ProdutoService);
  private readonly snackBar = inject(MatSnackBar);
  private readonly fb = inject(FormBuilder);

  protected readonly notas = signal<NotaFiscal[]>([]);
  protected readonly produtos = signal<Produto[]>([]);
  protected readonly carregando = signal(false);
  protected readonly salvando = signal(false);
  protected readonly imprimindoId = signal<number | null>(null);

  protected readonly colunas = ['numero', 'status', 'itens', 'acoes'];

  protected readonly formulario = this.fb.nonNullable.group({
    itens: this.fb.nonNullable.array([this.criarItem()])
  });

  protected get itens() {
    return this.formulario.controls.itens;
  }

  ngOnInit(): void {
    this.carregarProdutos();
    this.carregarNotas();
  }

  private criarItem() {
    return this.fb.nonNullable.group({
      produtoId: [0, [Validators.required, Validators.min(1)]],
      quantidade: [1, [Validators.required, Validators.min(1)]]
    });
  }

  protected adicionarItem(): void {
    this.itens.push(this.criarItem());
  }

  protected removerItem(indice: number): void {
    this.itens.removeAt(indice);
  }

  protected carregarProdutos(): void {
    this.produtoService.listar().subscribe({
      next: (produtos) => this.produtos.set(produtos),
      error: (erro) => this.avisar(mensagemDeErro(erro))
    });
  }

  protected carregarNotas(): void {
    this.carregando.set(true);

    this.notaService.listar()
      .pipe(finalize(() => this.carregando.set(false)))
      .subscribe({
        next: (notas) => this.notas.set(notas),
        error: (erro) => this.avisar(mensagemDeErro(erro))
      });
  }

  protected criar(): void {
    if (this.formulario.invalid) {
      this.formulario.markAllAsTouched();
      return;
    }

    this.salvando.set(true);

    this.notaService.criar(this.formulario.getRawValue())
      .pipe(finalize(() => this.salvando.set(false)))
      .subscribe({
        next: (nota) => {
          this.avisar(`Nota ${nota.numero} criada.`);
          this.limpar();
          this.carregarNotas();
        },
        error: (erro) => this.avisar(mensagemDeErro(erro))
      });
  }

  protected imprimir(nota: NotaFiscal): void {
    this.imprimindoId.set(nota.id);

    this.notaService.imprimir(nota.id)
      .pipe(finalize(() => this.imprimindoId.set(null)))
      .subscribe({
        next: (atualizada) => {
          this.avisar(`Nota ${atualizada.numero} impressa e fechada.`);
          this.carregarNotas();
          this.carregarProdutos();
        },
        error: (erro) => this.avisar(mensagemDeErro(erro))
      });
  }

  protected limpar(): void {
    this.diretivaFormulario().resetForm();
    this.itens.clear();
    this.itens.push(this.criarItem());
  }

  private avisar(mensagem: string): void {
    this.snackBar.open(mensagem, 'Fechar', { duration: 6000 });
  }
}