import { Component, OnInit, inject, signal, viewChild } from '@angular/core';
import { FormBuilder, FormGroupDirective, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatTableModule } from '@angular/material/table';
import { Observable, finalize } from 'rxjs';
import { Produto } from '../../models/produto';
import { mensagemDeErro } from '../../services/erro';
import { ProdutoService } from '../../services/produto.service';

@Component({
  selector: 'app-produtos',
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatCardModule,
    MatFormFieldModule,
    MatInputModule,
    MatProgressSpinnerModule,
    MatTableModule
  ],
  templateUrl: './produtos.html',
  styleUrl: './produtos.scss'
})
export class Produtos implements OnInit {
  private readonly diretivaFormulario = viewChild.required(FormGroupDirective);
  private readonly produtoService = inject(ProdutoService);
  private readonly snackBar = inject(MatSnackBar);
  private readonly fb = inject(FormBuilder);

  protected readonly produtos = signal<Produto[]>([]);
  protected readonly carregando = signal(false);
  protected readonly salvando = signal(false);
  protected readonly editandoId = signal<number | null>(null);

  protected readonly colunas = ['codigo', 'descricao', 'saldo', 'acoes'];

  protected readonly formulario = this.fb.nonNullable.group({
    codigo: ['', Validators.required],
    descricao: ['', Validators.required],
    saldo: [0, [Validators.required, Validators.min(0)]]
  });

  ngOnInit(): void {
    this.carregar();
  }

  protected carregar(): void {
    this.carregando.set(true);

    this.produtoService.listar()
      .pipe(finalize(() => this.carregando.set(false)))
      .subscribe({
        next: (produtos) => this.produtos.set(produtos),
        error: (erro) => this.avisar(mensagemDeErro(erro))
      });
  }

  protected salvar(): void {
    if (this.formulario.invalid) {
      this.formulario.markAllAsTouched();
      return;
    }

    this.salvando.set(true);

    const dados = this.formulario.getRawValue();
    const id = this.editandoId();

    const requisicao: Observable<unknown> = id === null
      ? this.produtoService.criar(dados)
      : this.produtoService.atualizar(id, dados);

    requisicao
      .pipe(finalize(() => this.salvando.set(false)))
      .subscribe({
        next: () => {
          this.avisar(id === null ? 'Produto cadastrado.' : 'Produto atualizado.');
          this.cancelar();
          this.carregar();
        },
        error: (erro) => this.avisar(mensagemDeErro(erro))
      });
  }

  protected editar(produto: Produto): void {
    this.editandoId.set(produto.id);
    this.formulario.setValue({
      codigo: produto.codigo,
      descricao: produto.descricao,
      saldo: produto.saldo
    });
  }

  protected cancelar(): void {
    this.editandoId.set(null);
    this.diretivaFormulario().resetForm({ codigo: '', descricao: '', saldo: 0 });
  }

  private avisar(mensagem: string): void {
    this.snackBar.open(mensagem, 'Fechar', { duration: 5000 });
  }
}