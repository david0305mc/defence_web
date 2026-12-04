export const SAVE_KEY='verdant-keep-save-v1', BACKUP_KEY=SAVE_KEY+'-backup';

// The storage provider is deliberately lazy: test mode never even opens storage.
export function createSaveStore({enabled=true,storage=()=>globalThis.localStorage,validate=()=>{}}={}) {
  return {
    load(){
      if(!enabled)return {saved:null,warning:''};
      let warning='';
      for(const key of [SAVE_KEY,BACKUP_KEY])try{const raw=storage().getItem(key);if(raw){const saved=JSON.parse(raw);validate(saved);return {saved,warning};}}catch{warning='저장 파일을 읽지 못해 이전 백업을 확인했습니다.';}
      return {saved:null,warning};
    },
    save(serialize){
      if(!enabled)return false;
      const raw=JSON.stringify(serialize()),store=storage(),old=store.getItem(SAVE_KEY);
      if(old)store.setItem(BACKUP_KEY,old);store.setItem(SAVE_KEY,raw);return true;
    }
  };
}
