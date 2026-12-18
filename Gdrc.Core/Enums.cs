using System;
using System.Collections.Generic;
using System.Text;

namespace Gdrc.Core;

public enum EstadoSocio { Inativo = 0, Ativo = 1 }

public enum TipoMovimento { Quota, Bar, Receita, Despesa, Transferencia }

public enum MeioPagamento { Dinheiro, MbWay, Transferencia, Outro }

/// <summary>Capa física onde a fatura está arquivada. Cada capa tem a sua numeração.</summary>
public enum CapaArquivo { Grupo, Bar }