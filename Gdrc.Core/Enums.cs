using System;
using System.Collections.Generic;
using System.Text;

namespace Gdrc.Core;

public enum EstadoSocio { Inativo = 0, Ativo = 1 }

public enum TipoMovimento { Quota, Bar, Receita, Despesa, Transferencia }

public enum MeioPagamento { Dinheiro, MbWay, Transferencia, Outro }

public enum CapaArquivo { Grupo, Bar }

public enum EstadoCartao { Pendente = 0, Entregue = 1 }

public enum ModalidadePagamento { Anual = 0, Mensal = 1 }