export interface Produto {
  id: number;
  codigo: string;
  descricao: string;
  saldo: number;
}

export interface ProdutoRequest {
  codigo: string;
  descricao: string;
  saldo: number;
}