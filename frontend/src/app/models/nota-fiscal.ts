export interface NotaFiscalItem {
  id: number;
  produtoId: number;
  produtoCodigo: string;
  produtoDescricao: string;
  quantidade: number;
}

export interface NotaFiscal {
  id: number;
  numero: number;
  status: string;
  criadaEm: string;
  itens: NotaFiscalItem[];
}

export interface NotaFiscalItemRequest {
  produtoId: number;
  quantidade: number;
}

export interface NotaFiscalRequest {
  itens: NotaFiscalItemRequest[];
}