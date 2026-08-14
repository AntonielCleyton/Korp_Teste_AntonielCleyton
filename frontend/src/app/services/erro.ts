import { HttpErrorResponse } from '@angular/common/http';

export function mensagemDeErro(erro: unknown): string {
  if (erro instanceof HttpErrorResponse) {
    if (erro.status === 0) {
      return 'Não foi possível conectar ao servidor. Verifique se os serviços estão no ar.';
    }

    const problema = erro.error;

    if (problema?.errors) {
      const primeiroCampo = Object.values(problema.errors)[0] as string[];
      return primeiroCampo?.[0] ?? 'Dados inválidos.';
    }

    if (problema?.detail) return problema.detail;
    if (problema?.title) return problema.title;
  }

  return 'Ocorreu um erro inesperado.';
}